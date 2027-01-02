// アイテムの 3D モデルの材質（docs/20 10 章）。Blender の道具（tools/items）が頂点に書いた材質を読む。絵は使わない。
// - 頂点の色 RGB: 色（sRGB。ここで光の量に比例する空間に直す）。A: 発光の強さ（色 × A × _GlowBoost）。
// - UV0: x = 金属、y = 滑らかさ。
// 主の光は URP の Lit と同じ式。映り込みはステージに反射のプローブがなくても金属が映えるように、スタジオの照明を式で作って映す
// （ItemStudio.hlsl）。どのステージの暗さでも形が読めるように縁の光（_RimColor）と下限の明るさ（_Lift）を足す。_Flash で白く光らせ（拾った・出た瞬間）、_Dissolve で画面の網目で抜いて消す（不透明のまま薄く見せる）。
// 影を受け、影を落とす。霧に溶ける。
Shader "Airerage/ItemLit"
{
    Properties
    {
        _GlowBoost ("Glow boost", Float) = 4
        _RimColor ("Rim color", Color) = (0.85, 0.92, 1, 1)
        _RimStrength ("Rim strength", Float) = 0.55
        _RimPower ("Rim power", Float) = 3
        _Lift ("Minimum brightness", Range(0, 1)) = 0.18
        _Flash ("Flash (0..1)", Range(0, 1)) = 0
        _FlashColor ("Flash color", Color) = (1, 1, 1, 1)
        _Dissolve ("Dissolve (0..1)", Range(0, 1)) = 0
        _EnvStrength ("Studio reflection", Float) = 1
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half _GlowBoost;
            half4 _RimColor;
            half _RimStrength;
            half _RimPower;
            half _Lift;
            half _Flash;
            half4 _FlashColor;
            half _Dissolve;
            half _EnvStrength;
        CBUFFER_END

        // 画面の 4×4 の網目で抜く（_Dissolve が 1 なら全部）。
        void DissolveClip(float4 positionCS)
        {
            if (_Dissolve <= 0.0)
            {
                return;
            }
            const float bayer[16] = { 0, 8, 2, 10, 12, 4, 14, 6, 3, 11, 1, 9, 15, 7, 13, 5 };
            uint2 p = uint2(positionCS.xy) % 4;
            clip((bayer[p.y * 4 + p.x] + 0.5) / 16.0 - _Dissolve);
        }
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "ItemStudio.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                half4 color : COLOR;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                half4 color : COLOR;
                float2 material : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                float3 normalWS : TEXCOORD2;
                float fogFactor : TEXCOORD3;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Varyings Vert(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);
                VertexPositionInputs position = GetVertexPositionInputs(input.positionOS.xyz);
                output.positionCS = position.positionCS;
                output.positionWS = position.positionWS;
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.color = half4(SRGBToLinear(input.color.rgb), input.color.a);
                output.material = input.uv;
                output.fogFactor = ComputeFogFactor(position.positionCS.z);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                DissolveClip(input.positionCS);
                half3 albedo = input.color.rgb;
                half metallic = saturate(input.material.x);
                half smoothness = saturate(input.material.y);
                half alpha = 1.0;
                BRDFData brdf;
                InitializeBRDFData(albedo, metallic, half3(0, 0, 0), smoothness, alpha, brdf);

                float3 n = NormalizeNormalPerPixel(input.normalWS);
                float3 v = GetWorldSpaceNormalizeViewDir(input.positionWS);
                float4 shadowCoord = TransformWorldToShadowCoord(input.positionWS);
                Light mainLight = GetMainLight(shadowCoord, input.positionWS, half4(1, 1, 1, 1));
                // 主の光（URP の Lit と同じ式）。
                half3 color = LightingPhysicallyBased(brdf, mainLight, n, v);
                // 間接光: 拡散はステージの環境の光（SH）、映り込みはスタジオの照明（ItemStudio.hlsl）。
                half fresnelTerm = Pow4(1.0 - saturate(dot(n, v)));
                half3 ambient = max(SampleSH(n), half3(0.25, 0.26, 0.3));
                half3 reflection = ItemStudioEnv(reflect(-v, n), brdf.perceptualRoughness) * _EnvStrength;
                color += ambient * brdf.diffuse + reflection * EnvironmentBRDFSpecular(brdf, fresnelTerm);
                // 暗いステージでも形が読めるように: 下限の明るさと、輪郭の光。
                half3 lifted = albedo * (1.0 - metallic * 0.5) * _Lift;
                color = max(color, lifted);
                half rim = pow(1.0 - saturate(dot(n, v)), _RimPower);
                color += _RimColor.rgb * rim * _RimStrength;
                color += albedo * input.color.a * _GlowBoost;
                color = lerp(color, _FlashColor.rgb * 2.0, saturate(_Flash));
                color = MixFog(color, input.fogFactor);
                return half4(color, 1.0);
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
            #pragma vertex ShadowVert
            #pragma fragment ShadowFrag
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;
            float3 _LightPosition;

            struct ShadowAttributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct ShadowVaryings
            {
                float4 positionCS : SV_POSITION;
            };

            ShadowVaryings ShadowVert(ShadowAttributes input)
            {
                ShadowVaryings output;
                UNITY_SETUP_INSTANCE_ID(input);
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
                output.positionCS = positionCS;
                return output;
            }

            half4 ShadowFrag(ShadowVaryings input) : SV_Target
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
            #pragma vertex DepthVert
            #pragma fragment DepthFrag
            #pragma multi_compile_instancing

            struct DepthAttributes
            {
                float4 positionOS : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct DepthVaryings
            {
                float4 positionCS : SV_POSITION;
            };

            DepthVaryings DepthVert(DepthAttributes input)
            {
                DepthVaryings output;
                UNITY_SETUP_INSTANCE_ID(input);
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                return output;
            }

            half DepthFrag(DepthVaryings input) : SV_Target
            {
                DissolveClip(input.positionCS);
                return input.positionCS.z;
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
            #pragma multi_compile_instancing

            struct NormalsAttributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct NormalsVaryings
            {
                float4 positionCS : SV_POSITION;
                float3 normalWS : TEXCOORD0;
            };

            NormalsVaryings NormalsVert(NormalsAttributes input)
            {
                NormalsVaryings output;
                UNITY_SETUP_INSTANCE_ID(input);
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                return output;
            }

            half4 NormalsFrag(NormalsVaryings input) : SV_Target
            {
                DissolveClip(input.positionCS);
                return half4(NormalizeNormalPerPixel(input.normalWS), 0.0);
            }
            ENDHLSL
        }
    }
}
