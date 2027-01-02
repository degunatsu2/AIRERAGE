// LED の点の面（陸上競技場の得点板。2026-12-14 のユーザーの要望: 各プレイヤーの順位とバンクコインを出す）。_MainTex は 1 画素が
// LED 1 つの色（黒は消灯）で、点で拾う（StadiumScoreboardView が試合の状態から描き直す）。面の上に LED の丸い粒を並べ、点いた粒は
// 色 × 強さ（1 より大きいと仕上げのにじみが出る）、消えた粒は暗い樹脂の色。遠くで粒が画素より小さくなったら、粒の模様をやめて
// 平均の明るさにする（モアレを出さない）。光を使わず、霧に溶ける。
Shader "Airerage/LedMatrix"
{
    Properties
    {
        _MainTex ("LED Colors", 2D) = "black" {}
        _Grid ("LED Count (x, y)", Vector) = (200, 88, 0, 0)
        _Intensity ("Intensity", Float) = 2.4
        _OffColor ("Off LED Color", Color) = (0.035, 0.04, 0.05, 1)
        _BoardColor ("Board Color", Color) = (0.008, 0.009, 0.012, 1)
        _DotSize ("Dot Size", Range(0.3, 1)) = 0.78
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        Pass
        {
            Name "ForwardUnlit"
            Tags { "LightMode" = "UniversalForward" }
            Cull Back
            ZWrite On

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_point_clamp);

            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                float4 _Grid;
                half _Intensity;
                half4 _OffColor;
                half4 _BoardColor;
                half _DotSize;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                half fogFactor : TEXCOORD1;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                VertexPositionInputs position = GetVertexPositionInputs(input.positionOS.xyz);
                output.positionCS = position.positionCS;
                output.uv = input.uv;
                output.fogFactor = ComputeFogFactor(position.positionCS.z);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float2 cell = input.uv * _Grid.xy;
                float2 center = (floor(cell) + 0.5) / _Grid.xy;
                half3 led = SAMPLE_TEXTURE2D_LOD(_MainTex, sampler_point_clamp, center, 0).rgb;
                // 粒の丸（縁は画素の幅でなめらかに）。
                float2 f = frac(cell) - 0.5;
                float d = length(f) * 2.0;
                float footprint = max(fwidth(cell.x), fwidth(cell.y));
                float edge = max(footprint * 1.5, 0.04);
                float dotMask = 1.0 - smoothstep(_DotSize - edge, _DotSize + edge, d);
                // 粒が画素より小さいほど、粒の面積の平均へ寄せる。
                float coverage = 0.785 * _DotSize * _DotSize;
                dotMask = lerp(dotMask, coverage, saturate(footprint * 1.6 - 0.6));
                // 点いた粒は中ほど明るく（LED のレンズ）。
                float lens = lerp(1.0, 1.25 - 0.5 * saturate(d), saturate(1.0 - footprint * 2.0));
                half lit = max(led.r, max(led.g, led.b));
                half3 dotColor = lit > 0.004 ? led * _Intensity * lens : _OffColor.rgb;
                half3 color = lerp(_BoardColor.rgb, dotColor, dotMask);
                color = MixFog(color, input.fogFactor);
                return half4(color, 1.0);
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R

            HLSLPROGRAM
            #pragma vertex DepthVert
            #pragma fragment DepthFrag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            float4 DepthVert(float4 positionOS : POSITION) : SV_POSITION
            {
                return TransformObjectToHClip(positionOS.xyz);
            }

            half DepthFrag() : SV_Target
            {
                return 0;
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On

            HLSLPROGRAM
            #pragma vertex NormalsVert
            #pragma fragment NormalsFrag
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Packing.hlsl"

            struct NormalsAttributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
            };

            struct NormalsVaryings
            {
                float4 positionCS : SV_POSITION;
                float3 normalWS : TEXCOORD0;
            };

            NormalsVaryings NormalsVert(NormalsAttributes input)
            {
                NormalsVaryings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                return output;
            }

            half4 NormalsFrag(NormalsVaryings input) : SV_Target
            {
                float3 n = NormalizeNormalPerPixel(input.normalWS);
                #if defined(_GBUFFER_NORMALS_OCT)
                    float2 octahedral = PackNormalOctQuadEncode(n);
                    return half4(PackFloat2To888(saturate(octahedral * 0.5 + 0.5)), 0.0);
                #else
                    return half4(n, 0.0);
                #endif
            }
            ENDHLSL
        }
    }

    FallBack Off
}
