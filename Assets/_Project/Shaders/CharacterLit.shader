// キャラクターの 3D モデルの材質（docs/13 3.37）。絵は tools/characters の道具が描く。
// - _BaseMap: 色。塗装の所は、塗る色に掛ける明るさ（リニアの 0.5 = そのままの色）。
// - _PaintMap: R = 主の塗装、G = 副の塗装、B = 印、A = プレイヤーの色。色違い（CharacterPalettes）とプレイヤーの色は、材質の色だけを替える。
// - _MaskMap: R = 金属、G = くぼみの影、B = 発光、A = なめらかさ。 - _BumpMap: 細かな凹凸。
// 主の光は URP の Lit と同じ式、映り込みはアイテムと同じスタジオの照明（ItemStudio.hlsl。どのステージでも金属が映える）。暗いステージでも
// 形が読めるように、下限の明るさ（_Lift）と、プレイヤーの色を混ぜた縁の光（_RimColor）を足す。
// _Gear が 1 の材質（履帯と車輪）は、_Roll（進んだ長さ m）で頂点を動かす: 履帯の板は、絵のほかの UV に焼いた「半分・1 枚分進んだ形」の間を
// つなぎ、車輪は中心のまわりに回す（tools/characters/juggernaut/export.py）。
Shader "Airerage/CharacterLit"
{
    Properties
    {
        [NoScaleOffset] _BaseMap ("Base", 2D) = "gray" {}
        [NoScaleOffset] _PaintMap ("Paint (main, second, marks, player)", 2D) = "black" {}
        [NoScaleOffset] _MaskMap ("Mask (metal, occlusion, glow, smoothness)", 2D) = "black" {}
        [NoScaleOffset] [Normal] _BumpMap ("Normal", 2D) = "bump" {}
        _PaintColor ("Paint", Color) = (0.37, 0.47, 0.23, 1)
        _PaintColor2 ("Second paint", Color) = (0.22, 0.29, 0.155, 1)
        _MarkColor ("Marks", Color) = (0.94, 0.88, 0.7, 1)
        _IdentColor ("Player color", Color) = (0.25, 0.75, 1, 1)
        _GlowBoost ("Glow boost", Float) = 2.6
        _Lift ("Minimum brightness", Range(0, 1)) = 0.22
        _RimColor ("Rim color", Color) = (0.85, 0.92, 1, 1)
        _RimStrength ("Rim strength", Float) = 0.45
        _RimPower ("Rim power", Float) = 3.2
        _EnvStrength ("Studio reflection", Float) = 0.9
        _Flash ("Flash (0..1)", Range(0, 1)) = 0
        _FlashColor ("Flash color", Color) = (1, 1, 1, 1)
        [Toggle] _Gear ("Running gear (moves with _Roll)", Float) = 0
        _Roll ("Rolled distance (m)", Float) = 0
        _TrackPitch ("Track link length (m)", Float) = 0.08784
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _PaintColor;
            half4 _PaintColor2;
            half4 _MarkColor;
            half4 _IdentColor;
            half4 _RimColor;
            half4 _FlashColor;
            half _GlowBoost;
            half _Lift;
            half _RimStrength;
            half _RimPower;
            half _EnvStrength;
            half _Flash;
            float _Gear;
            float _Roll;
            float _TrackPitch;
        CBUFFER_END

        float2 Turn(float2 v, float s, float c)
        {
            return float2(v.x * c - v.y * s, v.x * s + v.y * c);
        }

        // 履帯と車輪を _Roll だけ進める。a・b・c は UV1〜UV3。
        void MoveGear(inout float3 position, inout float3 normal, inout float3 tangent, float2 a, float2 b, float2 c)
        {
            if (_Gear < 0.5 || c.y > 1500.0)
            {
                return;
            }
            float angle;
            if (c.y > 500.0)
            {
                angle = -_Roll * b.x;
                float s, k;
                sincos(angle, s, k);
                position.xy = a + Turn(position.xy - a, s, k);
            }
            else
            {
                float phase = frac(_Roll / _TrackPitch) * 2.0;
                float2 from = phase < 1.0 ? position.xy : a;
                float2 to = phase < 1.0 ? a : b;
                float t = phase < 1.0 ? phase : phase - 1.0;
                position.xy = lerp(from, to, t);
                angle = phase < 1.0 ? c.x * t : lerp(c.x, c.y, t);
            }
            float sn, cs;
            sincos(angle, sn, cs);
            normal.xy = Turn(normal.xy, sn, cs);
            tangent.xy = Turn(tangent.xy, sn, cs);
        }
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "ItemStudio.hlsl"

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);
            TEXTURE2D(_PaintMap);
            TEXTURE2D(_MaskMap);
            TEXTURE2D(_BumpMap);

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float4 tangentOS : TANGENT;
                float2 uv : TEXCOORD0;
                float2 motionA : TEXCOORD1;
                float2 motionB : TEXCOORD2;
                float2 motionC : TEXCOORD3;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                float3 normalWS : TEXCOORD2;
                float4 tangentWS : TEXCOORD3;
                float fogFactor : TEXCOORD4;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output = (Varyings)0;
                float3 position = input.positionOS.xyz;
                float3 normal = input.normalOS;
                float3 tangent = input.tangentOS.xyz;
                MoveGear(position, normal, tangent, input.motionA, input.motionB, input.motionC);
                VertexPositionInputs p = GetVertexPositionInputs(position);
                output.positionCS = p.positionCS;
                output.positionWS = p.positionWS;
                output.normalWS = TransformObjectToWorldNormal(normal);
                output.tangentWS = float4(TransformObjectToWorldDir(tangent), input.tangentOS.w * GetOddNegativeScale());
                output.uv = input.uv;
                output.fogFactor = ComputeFogFactor(p.positionCS.z);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                half3 base = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv).rgb;
                half4 paint = SAMPLE_TEXTURE2D(_PaintMap, sampler_BaseMap, input.uv);
                half4 mask = SAMPLE_TEXTURE2D(_MaskMap, sampler_BaseMap, input.uv);
                half3 bump = UnpackNormal(SAMPLE_TEXTURE2D(_BumpMap, sampler_BaseMap, input.uv));

                half rest = saturate(1.0 - dot(paint, half4(1, 1, 1, 1)));
                half3 tint = rest + 2.0 * (paint.r * _PaintColor.rgb + paint.g * _PaintColor2.rgb + paint.b * _MarkColor.rgb + paint.a * _IdentColor.rgb);
                half3 albedo = saturate(base * tint);
                half metallic = mask.r;
                half occlusion = mask.g;
                half smoothness = mask.a;
                half alpha = 1.0;
                BRDFData brdf;
                InitializeBRDFData(albedo, metallic, half3(0, 0, 0), smoothness, alpha, brdf);

                float3 normalWS = normalize(input.normalWS);
                float3 bitangentWS = input.tangentWS.w * cross(normalWS, input.tangentWS.xyz);
                float3 n = normalize(input.tangentWS.xyz * bump.x + bitangentWS * bump.y + normalWS * bump.z);
                float3 v = GetWorldSpaceNormalizeViewDir(input.positionWS);
                Light mainLight = GetMainLight(TransformWorldToShadowCoord(input.positionWS), input.positionWS, half4(1, 1, 1, 1));
                half3 color = LightingPhysicallyBased(brdf, mainLight, n, v) * lerp(0.6, 1.0, occlusion);
                half fresnelTerm = Pow4(1.0 - saturate(dot(n, v)));
                half3 ambient = max(SampleSH(n) * 1.15, half3(0.46, 0.48, 0.53) * (0.72 + 0.28 * n.y));
                half3 reflection = ItemStudioEnv(reflect(-v, n), brdf.perceptualRoughness) * _EnvStrength;
                color += (ambient * brdf.diffuse + reflection * EnvironmentBRDFSpecular(brdf, fresnelTerm)) * occlusion;
                color = max(color, albedo * (1.0 - metallic * 0.5) * _Lift * occlusion);
                half rim = pow(1.0 - saturate(dot(normalWS, v)), _RimPower) * saturate(0.45 + normalWS.y * 0.55);
                color += _RimColor.rgb * rim * _RimStrength * occlusion;
                color += albedo * mask.b * _GlowBoost;
                // 光らせるときも、明るさの差を残して形が読めるようにする。
                color = lerp(color, _FlashColor.rgb * (0.55 + 1.1 * Luminance(color)), saturate(_Flash));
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
                float2 motionA : TEXCOORD1;
                float2 motionB : TEXCOORD2;
                float2 motionC : TEXCOORD3;
            };

            float4 ShadowVert(ShadowAttributes input) : SV_POSITION
            {
                float3 position = input.positionOS.xyz;
                float3 normal = input.normalOS;
                float3 tangent = float3(1, 0, 0);
                MoveGear(position, normal, tangent, input.motionA, input.motionB, input.motionC);
                float3 positionWS = TransformObjectToWorld(position);
                float3 normalWS = TransformObjectToWorldNormal(normal);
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

            struct DepthAttributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 motionA : TEXCOORD1;
                float2 motionB : TEXCOORD2;
                float2 motionC : TEXCOORD3;
            };

            float4 DepthVert(DepthAttributes input) : SV_POSITION
            {
                float3 position = input.positionOS.xyz;
                float3 normal = input.normalOS;
                float3 tangent = float3(1, 0, 0);
                MoveGear(position, normal, tangent, input.motionA, input.motionB, input.motionC);
                return TransformObjectToHClip(position);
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

            struct NormalsAttributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 motionA : TEXCOORD1;
                float2 motionB : TEXCOORD2;
                float2 motionC : TEXCOORD3;
            };

            struct NormalsVaryings
            {
                float4 positionCS : SV_POSITION;
                float3 normalWS : TEXCOORD0;
            };

            NormalsVaryings NormalsVert(NormalsAttributes input)
            {
                NormalsVaryings output;
                float3 position = input.positionOS.xyz;
                float3 normal = input.normalOS;
                float3 tangent = float3(1, 0, 0);
                MoveGear(position, normal, tangent, input.motionA, input.motionB, input.motionC);
                output.positionCS = TransformObjectToHClip(position);
                output.normalWS = TransformObjectToWorldNormal(normal);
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
