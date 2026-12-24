// 人のキャラクターの 3D モデルの材質（docs/26）。立ち絵のような 2 段の塗り分けと、線画の輪郭線。絵は tools/characters の道具が描く。
// - _BaseMap: 明るい面の色。_ShadeMap: 影の面の色。影の色を絵で持つので、肌は赤み、服は青みの影になる（主の光の色で暗くするだけではない）。
// - _Edge: 明るい面と影の面の境目（光の当たり方 0〜1）。材質ごとに違う。−1 なら影を付けない（目と口）。
// - 頂点の色: R = 輪郭線の太さ（0 で線なし）、G = 影を出しにくくする度合い（まぶた・鼻の下の細かな凹凸で、顔に影の染みが出ないように）。
// 輪郭線は、面を法線の向きへ押し出して裏だけを描く。太さは実寸（_OutlineWidth m）で、遠くでは画面の _OutlinePixels より細くしない。
// - _Cull: 0 なら両面を描く（縮んで裏返る面のある上着・ショーツ・顔）。裏の面は、向きを反対にして塗る。
// 光は主の光だけ。色は絵のままを基本に、ステージの光の色と明るさを _LightInfluence の割合だけ混ぜる。
Shader "Airerage/CharacterToon"
{
    Properties
    {
        [NoScaleOffset] _BaseMap ("Lit color", 2D) = "white" {}
        [NoScaleOffset] _ShadeMap ("Shade color", 2D) = "gray" {}
        _Edge ("Shade edge", Range(-1, 1)) = 0.3
        _Soft ("Edge softness", Range(0.001, 0.3)) = 0.022
        _ReceiveShadow ("Cast shadows on this", Range(0, 1)) = 1
        _LightInfluence ("Stage light influence", Range(0, 1)) = 0.35
        _OutlineColor ("Outline color", Color) = (0.102, 0.082, 0.094, 1)
        _OutlineWidth ("Outline width (m)", Float) = 0.0013
        _OutlinePixels ("Outline minimum (pixels)", Float) = 0.7
        [Enum(Both, 0, Front, 2)] _Cull ("Sides", Float) = 2
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _OutlineColor;
            float _OutlineWidth;
            float _OutlinePixels;
            half _Edge;
            half _Soft;
            half _ReceiveShadow;
            half _LightInfluence;
            half _Cull;
        CBUFFER_END
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Cull [_Cull]

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);
            TEXTURE2D(_ShadeMap);

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                float3 normalWS : TEXCOORD2;
                half lit : TEXCOORD3;
                float fogFactor : TEXCOORD4;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                VertexPositionInputs p = GetVertexPositionInputs(input.positionOS.xyz);
                output.positionCS = p.positionCS;
                output.positionWS = p.positionWS;
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.uv = input.uv;
                output.lit = input.color.g;
                output.fogFactor = ComputeFogFactor(p.positionCS.z);
                return output;
            }

            half4 Frag(Varyings input, FRONT_FACE_TYPE face : FRONT_FACE_SEMANTIC) : SV_Target
            {
                half3 base = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv).rgb;
                half3 shade = SAMPLE_TEXTURE2D(_ShadeMap, sampler_BaseMap, input.uv).rgb;
                float3 n = normalize(input.normalWS) * IS_FRONT_VFACE(face, 1.0, -1.0);
                Light light = GetMainLight(TransformWorldToShadowCoord(input.positionWS), input.positionWS, half4(1, 1, 1, 1));

                half facing = saturate(dot(n, light.direction));
                half t = saturate((facing - (_Edge - input.lit - _Soft)) / (2.0 * _Soft));
                t *= lerp(1.0, smoothstep(0.35, 0.65, light.shadowAttenuation), _ReceiveShadow * step(0.0, _Edge));
                half3 color = lerp(shade, base, t);

                half3 stage = saturate(light.color * 0.75 + max(SampleSH(half3(0, 1, 0)), 0) * 0.5);
                color *= lerp(half3(1, 1, 1), max(stage, 0.35), _LightInfluence);
                return half4(MixFog(color, input.fogFactor), 1.0);
            }
            ENDHLSL
        }

        Pass
        {
            Name "Outline"
            Tags { "LightMode" = "SRPDefaultUnlit" }
            Cull Front

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex OutlineVert
            #pragma fragment OutlineFrag
            #pragma multi_compile_fog

            struct OutlineAttributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                half4 color : COLOR;
            };

            struct OutlineVaryings
            {
                float4 positionCS : SV_POSITION;
                half width : TEXCOORD0;
                float fogFactor : TEXCOORD1;
            };

            OutlineVaryings OutlineVert(OutlineAttributes input)
            {
                OutlineVaryings output;
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                float3 normalWS = TransformObjectToWorldNormal(input.normalOS);
                // その距離での 1 ピクセルの大きさ（m）。
                float pixel = 2.0 * max(TransformWorldToHClip(positionWS).w, 0.01) / (abs(UNITY_MATRIX_P._m11) * _ScreenParams.y);
                float scale = length(float3(UNITY_MATRIX_M._m00, UNITY_MATRIX_M._m10, UNITY_MATRIX_M._m20));
                float width = max(_OutlineWidth * scale, _OutlinePixels * pixel) * input.color.r;
                output.positionCS = TransformWorldToHClip(positionWS + normalWS * width);
                output.width = input.color.r;
                output.fogFactor = ComputeFogFactor(output.positionCS.z);
                return output;
            }

            half4 OutlineFrag(OutlineVaryings input) : SV_Target
            {
                clip(input.width - 0.05);
                return half4(MixFog(_OutlineColor.rgb, input.fogFactor), 1.0);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On
            ZTest LEqual
            ColorMask 0

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex ShadowVert
            #pragma fragment ShadowFrag
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;
            float3 _LightPosition;

            struct ShadowAttributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
            };

            float4 ShadowVert(ShadowAttributes input) : SV_POSITION
            {
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                float3 normalWS = TransformObjectToWorldNormal(input.normalOS);
                #if defined(_CASTING_PUNCTUAL_LIGHT_SHADOW)
                    float3 lightDirection = normalize(_LightPosition - positionWS);
                #else
                    float3 lightDirection = _LightDirection;
                #endif
                float4 positionCS = TransformWorldToHClip(ApplyShadowBias(positionWS, normalWS, lightDirection));
                #if UNITY_REVERSED_Z
                    positionCS.z = min(positionCS.z, UNITY_NEAR_CLIP_VALUE);
                #else
                    positionCS.z = max(positionCS.z, UNITY_NEAR_CLIP_VALUE);
                #endif
                return positionCS;
            }

            half4 ShadowFrag() : SV_Target
            {
                return 0;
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
            #pragma target 3.5
            #pragma vertex DepthVert
            #pragma fragment DepthFrag

            float4 DepthVert(float4 positionOS : POSITION) : SV_POSITION
            {
                return TransformObjectToHClip(positionOS.xyz);
            }

            half DepthFrag(float4 positionCS : SV_POSITION) : SV_Target
            {
                return positionCS.z;
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex NormalsVert
            #pragma fragment NormalsFrag

            struct NormalsVaryings
            {
                float4 positionCS : SV_POSITION;
                float3 normalWS : TEXCOORD0;
            };

            NormalsVaryings NormalsVert(float4 positionOS : POSITION, float3 normalOS : NORMAL)
            {
                NormalsVaryings output;
                output.positionCS = TransformObjectToHClip(positionOS.xyz);
                output.normalWS = TransformObjectToWorldNormal(normalOS);
                return output;
            }

            half4 NormalsFrag(NormalsVaryings input) : SV_Target
            {
                return half4(normalize(input.normalWS), 0.0);
            }
            ENDHLSL
        }
    }
}
