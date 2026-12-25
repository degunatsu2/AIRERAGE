// 光のワイヤー（docs/28 4 章）。LineRenderer の太い帯（幅 _Width m）の中に、細い白い芯・色の光・絡み合う 2 本の細い波と、接続点へゆっくり流れるやわらかい明るさの波を描く。
// uv.x は線に沿った長さ（m。LineRenderer の Tile）、uv.y は幅の向き。色は頂点の色（コアと同じ色。電気を帯びたときは電気の色）。
// 遠いカメラでも細くなりすぎて消えないように、線の太さは画面の 1 ピクセルを下回らないようにする。
Shader "Airerage/ResonanceWire"
{
    Properties
    {
        _Width ("Band width (m)", Float) = 0.6
        _Core ("Core half width (m)", Float) = 0.021
        _Wave ("Wave: amplitude (m), length (m), speed, half width (m)", Vector) = (0.1, 1.3, 9, 0.012)
        _Swell ("Swell: spacing (m), speed (m/s), strength", Vector) = (6, 5, 0.3, 0)
        _Glow ("Glow", Float) = 1.6
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent+18" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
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

            CBUFFER_START(UnityPerMaterial)
                float _Width;
                float _Core;
                float4 _Wave;
                float4 _Swell;
                float _Glow;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                half4 color : COLOR;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                half4 color : COLOR;
                float2 uv : TEXCOORD0;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.color = input.color;
                output.uv = input.uv;
                return output;
            }

            // 中心から distance の所にある、半分の太さ half の線の濃さ（縁は画面の 1 ピクセルでぼかす）。
            float Line(float distance, float halfWidth, float pixel)
            {
                float w = max(halfWidth, pixel * 0.6);
                return saturate((w - distance) / pixel + 0.5) * saturate(halfWidth / w * 1.6);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float along = input.uv.x;
                float y = (input.uv.y - 0.5) * _Width;
                float pixel = max(fwidth(y), 1e-4);

                // 接続点へ向かってゆっくり流れる明るさの波。境目を作らず、太さも変えない（はっきりした光が 1 秒に何度も
                // 通ると、線の全体が点滅して見える。ユーザーの指摘、2026-12-25）。
                float swell = 0.5 + 0.5 * cos(6.2832 * (along - _Time.y * _Swell.y) / _Swell.x);

                float core = Line(abs(y), _Core, pixel) * (1.0 - _Swell.z * (1.0 - swell));
                float body = Line(abs(y), _Core * 2.6, pixel * 2.0);
                float fade = smoothstep(0.5 * _Width, 0.25 * _Width, abs(y));
                float glow = exp(-abs(y) / 0.06) * fade;

                // 芯に絡む 2 本の波（手前にある所は明るく、奥は暗い）。
                float phase = 6.2832 * along / _Wave.y - _Time.y * _Wave.z;
                float a = Line(abs(y - sin(phase) * _Wave.x), _Wave.w, pixel) * (0.68 + 0.22 * cos(phase));
                float b = Line(abs(y + sin(phase) * _Wave.x), _Wave.w, pixel) * (0.68 - 0.22 * cos(phase));
                float strands = saturate(a + b);

                // 明るい空の前でも形が分かるように、外側は濃い色を薄くかぶせ、内側ほど鮮やかに、芯だけを白く光らせる。
                half3 tint = input.color.rgb;
                half3 deep = tint * 0.32;
                half3 white = lerp(tint, half3(1, 1, 1), 0.88);
                float vivid = saturate(body + strands + glow * (0.5 + _Swell.z * swell));
                half3 rgb = lerp(deep * glow, tint * 1.08, vivid) + (white * _Glow - tint) * saturate(core);
                float cover = saturate(max(vivid, glow * 0.8) + core);
                return half4(max(rgb, 0.0), cover) * input.color.a;
            }
            ENDHLSL
        }
    }

    FallBack Off
}
