// 人のキャラクターの 3D モデルの材質（docs/26）。立ち絵のような 2 段の塗り分けと、線画の輪郭線。絵は tools/characters の道具が描く。
// - _BaseMap: 明るい面の色。_ShadeMap: 影の面の色。影の色を絵で持つので、肌は赤み、服は青みの影になる（主の光の色で暗くするだけではない）。
// - _Edge: 明るい面と影の面の境目（光の当たり方 0〜1）。材質ごとに違う。−1 なら影を付けない（目と口）。
// - 頂点の色: R = 輪郭線の太さ（0 で線なし）、G = 影を出しにくくする度合い（まぶた・鼻の下の細かな凹凸で、顔に影の染みが出ないように）。
// 輪郭線は、面を法線の向きへ押し出して裏だけを描く。太さは実寸（_OutlineWidth m）で、遠くでは画面の _OutlinePixels より細くしない。
// - _Cull: 0 なら両面を描く（縮んで裏返る面のある上着・ショーツ・顔）。裏の面は、向きを反対にして塗る。
// 光は主の光だけ。色は絵のままを基本に、ステージの光の色と明るさを _LightInfluence の割合だけ混ぜる。
// 試合では、HumanoidModelView が MaterialPropertyBlock で次の値を渡す（ふだんは 0 で、何もしない）。
// - _Flash・_FlashColor: 攻撃を受けた瞬間などに、全体を光らせる（Airerage/CharacterLit と同じ）。
// - _OwnerColor・_OwnerPixels: だれのキャラクターかを示す色の縁。体のいちばん外側にだけ出る。太さは、画面の高さが 1080 のときのピクセル。
// - _ZoneTo0〜3・_ShadeTo0〜3: 色違い（CharacterLooks）。_ZoneMap の R・G・B・A が、画素ごとの役（上着の主な色・差し色・髪など）の重み。元の色 _ZoneFrom・
//   _ShadeFrom（材質が持つ）との差を保ったまま、新しい色へ移す。色は OKLab（見た目の明るさと色み）で持ち、w が 0 の役は塗り替えない。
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
        [HideInInspector] _Flash ("Flash (0..1)", Range(0, 1)) = 0
        [HideInInspector] _FlashColor ("Flash color", Color) = (1, 1, 1, 1)
        [HideInInspector] _OwnerColor ("Owner color (alpha 0 = none)", Color) = (0, 0, 0, 0)
        [HideInInspector] _OwnerPixels ("Owner line (pixels at 1080p)", Float) = 0
        [NoScaleOffset] _ZoneMap ("Recolor zones", 2D) = "red" {}
        [HideInInspector] _ZoneRoles ("Color roles of the zones (-1 = none)", Vector) = (-1, -1, -1, -1)
        [HideInInspector] _ZoneTurn ("How much hue difference to keep", Vector) = (1, 1, 1, 1)
        [HideInInspector] _Recolor ("Recolor (0 or 1)", Float) = 0
        [HideInInspector] _ZoneFrom0 ("Original color 0", Vector) = (0, 0, 0, 0)
        [HideInInspector] _ZoneFrom1 ("Original color 1", Vector) = (0, 0, 0, 0)
        [HideInInspector] _ZoneFrom2 ("Original color 2", Vector) = (0, 0, 0, 0)
        [HideInInspector] _ZoneFrom3 ("Original color 3", Vector) = (0, 0, 0, 0)
        [HideInInspector] _ShadeFrom0 ("Original shade 0", Vector) = (0, 0, 0, 0)
        [HideInInspector] _ShadeFrom1 ("Original shade 1", Vector) = (0, 0, 0, 0)
        [HideInInspector] _ShadeFrom2 ("Original shade 2", Vector) = (0, 0, 0, 0)
        [HideInInspector] _ShadeFrom3 ("Original shade 3", Vector) = (0, 0, 0, 0)
        [HideInInspector] _ZoneTo0 ("New color 0", Vector) = (0, 0, 0, 0)
        [HideInInspector] _ZoneTo1 ("New color 1", Vector) = (0, 0, 0, 0)
        [HideInInspector] _ZoneTo2 ("New color 2", Vector) = (0, 0, 0, 0)
        [HideInInspector] _ZoneTo3 ("New color 3", Vector) = (0, 0, 0, 0)
        [HideInInspector] _ShadeTo0 ("New shade 0", Vector) = (0, 0, 0, 0)
        [HideInInspector] _ShadeTo1 ("New shade 1", Vector) = (0, 0, 0, 0)
        [HideInInspector] _ShadeTo2 ("New shade 2", Vector) = (0, 0, 0, 0)
        [HideInInspector] _ShadeTo3 ("New shade 3", Vector) = (0, 0, 0, 0)
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _OutlineColor;
            half4 _FlashColor;
            half4 _OwnerColor;
            float4 _ZoneRoles;
            float4 _ZoneTurn;
            float4 _ZoneFrom0, _ZoneFrom1, _ZoneFrom2, _ZoneFrom3;
            float4 _ShadeFrom0, _ShadeFrom1, _ShadeFrom2, _ShadeFrom3;
            float4 _ZoneTo0, _ZoneTo1, _ZoneTo2, _ZoneTo3;
            float4 _ShadeTo0, _ShadeTo1, _ShadeTo2, _ShadeTo3;
            float _OutlineWidth;
            float _OutlinePixels;
            half _Edge;
            half _Soft;
            half _ReceiveShadow;
            half _LightInfluence;
            half _Cull;
            half _Flash;
            float _OwnerPixels;
            half _Recolor;
        CBUFFER_END

        // その距離での、画面の 1 ピクセルの大きさ（m）。rows は画面の高さのピクセル数。
        float PixelSize(float3 positionWS, float rows)
        {
            return 2.0 * max(TransformWorldToHClip(positionWS).w, 0.01) / (abs(UNITY_MATRIX_P._m11) * rows);
        }

        // 線画の輪郭線の太さ（m）。weight は頂点の色の R。
        float LineWidth(float3 positionWS, half weight)
        {
            float scale = length(float3(UNITY_MATRIX_M._m00, UNITY_MATRIX_M._m10, UNITY_MATRIX_M._m20));
            return max(_OutlineWidth * scale, _OutlinePixels * PixelSize(positionWS, _ScreenParams.y)) * weight;
        }

        half3 Flashed(half3 color)
        {
            return lerp(color, _FlashColor.rgb * (0.55 + 1.1 * Luminance(color)), saturate(_Flash));
        }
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
            TEXTURE2D(_ZoneMap);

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

            float3 ToLab(float3 c)
            {
                float3 lms = pow(max(float3(dot(c, float3(0.4122214708, 0.5363325363, 0.0514459929)), dot(c, float3(0.2119034982, 0.6806995451, 0.1073969566)),
                    dot(c, float3(0.0883024619, 0.2817188376, 0.6299787005))), 0.0), 1.0 / 3.0);
                return float3(dot(lms, float3(0.2104542553, 0.7936177850, -0.0040720468)), dot(lms, float3(1.9779984951, -2.4285922050, 0.4505937099)),
                    dot(lms, float3(0.0259040371, 0.7827717662, -0.8086757660)));
            }

            float3 FromLab(float3 lab)
            {
                float3 lms = float3(dot(lab, float3(1, 0.3963377774, 0.2158037573)), dot(lab, float3(1, -0.1055613458, -0.0638541728)), dot(lab, float3(1, -0.0894841775, -1.2914855480)));
                lms = lms * lms * lms;
                return saturate(float3(dot(lms, float3(4.0767416621, -3.3077115913, 0.2309699292)), dot(lms, float3(-1.2684380046, 2.6097574011, -0.3413193965)),
                    dot(lms, float3(-0.0041960863, -0.7034186147, 1.7076147010))));
            }

            // 色違い: 絵の色 p の、元の色 from（w = 色みを回すか。0 なら足す）との差を保って、新しい色 to（w = 暗い所の出し方。0 なら替えない）へ移す。
            // turn は、色みの回りの差の残し方（1 = そのまま。目は、差を弱めたり反対へ回したりして、黄色い目の上が緑にならないようにする）。
            float3 Shift(float3 p, float4 from, float4 to, float turn)
            {
                float ratio = max(p.x, 0.0) / max(from.x, 0.02);
                float light = ratio < 1.0 ? to.x * pow(ratio, to.w) : to.x + (p.x - from.x) * (1.0 - to.x) / max(1.0 - from.x, 0.15);
                float2 d = p.yz - from.yz;
                // 色みのある色どうし: 元の色から見た「回りと濃さの比」を、新しい色に掛ける。
                float2 z = float2(dot(p.yz, from.yz), from.y * p.z - from.z * p.y) / max(dot(from.yz, from.yz), 1e-5);
                float size = max(length(z), 1e-3);
                z.y *= turn;
                z *= min(size, 1.5) / max(length(z), 1e-3);
                float2 turned = float2(to.y * z.x - to.z * z.y, to.y * z.y + to.z * z.x);
                float2 added = to.yz * min(light / max(to.x, 0.02), 1.15) + d * 0.6;
                return float3(light, lerp(added, turned, from.w));
            }

            half3 Repaint(half3 color, half4 zones, float4 from[4], float4 to[4])
            {
                float3 p = ToLab(color);
                float3 result = p;
                [unroll]
                for (int i = 0; i < 4; i++)
                {
                    result += to[i].w > 0.0 ? zones[i] * (Shift(p, from[i], to[i], _ZoneTurn[i]) - p) : 0.0;
                }
                return FromLab(result);
            }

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
                if (_Recolor > 0.5)
                {
                    half4 zones = SAMPLE_TEXTURE2D(_ZoneMap, sampler_BaseMap, input.uv);
                    float4 from[4] = { _ZoneFrom0, _ZoneFrom1, _ZoneFrom2, _ZoneFrom3 };
                    float4 to[4] = { _ZoneTo0, _ZoneTo1, _ZoneTo2, _ZoneTo3 };
                    float4 shadeFrom[4] = { _ShadeFrom0, _ShadeFrom1, _ShadeFrom2, _ShadeFrom3 };
                    float4 shadeTo[4] = { _ShadeTo0, _ShadeTo1, _ShadeTo2, _ShadeTo3 };
                    base = Repaint(base, zones, from, to);
                    shade = Repaint(shade, zones, shadeFrom, shadeTo);
                }
                float3 n = normalize(input.normalWS) * IS_FRONT_VFACE(face, 1.0, -1.0);
                Light light = GetMainLight(TransformWorldToShadowCoord(input.positionWS), input.positionWS, half4(1, 1, 1, 1));

                half facing = saturate(dot(n, light.direction));
                half t = saturate((facing - (_Edge - input.lit - _Soft)) / (2.0 * _Soft));
                t *= lerp(1.0, smoothstep(0.35, 0.65, light.shadowAttenuation), _ReceiveShadow * step(0.0, _Edge));
                half3 color = lerp(shade, base, t);

                half3 stage = saturate(light.color * 0.75 + max(SampleSH(half3(0, 1, 0)), 0) * 0.5);
                color *= lerp(half3(1, 1, 1), max(stage, 0.35), _LightInfluence);
                color = Flashed(color);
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
                output.positionCS = TransformWorldToHClip(positionWS + normalWS * LineWidth(positionWS, input.color.r));
                output.width = input.color.r;
                output.fogFactor = ComputeFogFactor(output.positionCS.z);
                return output;
            }

            half4 OutlineFrag(OutlineVaryings input) : SV_Target
            {
                clip(input.width - 0.05);
                return half4(MixFog(Flashed(_OutlineColor.rgb), input.fogFactor), 1.0);
            }
            ENDHLSL
        }

        // だれのキャラクターかを示す色の縁: 輪郭線よりさらに外へ押し出した裏の面を、体の奥へずらして描く。腕と胴の重なりなどの
        // 内側の線は体に隠れて、体のいちばん外側の線だけが残る。
        Pass
        {
            Name "OwnerLine"
            Tags { "LightMode" = "UniversalForwardOnly" }
            Cull Front

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex OwnerVert
            #pragma fragment OwnerFrag

            struct OwnerAttributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                half4 color : COLOR;
            };

            struct OwnerVaryings
            {
                float4 positionCS : SV_POSITION;
                half width : TEXCOORD0;
            };

            OwnerVaryings OwnerVert(OwnerAttributes input)
            {
                OwnerVaryings output;
                output.width = input.color.r;
                if (_OwnerColor.a <= 0.0 || _OwnerPixels <= 0.0)
                {
                    output.positionCS = float4(0, 0, 0, 0);     // 1 点につぶれた三角は描かれない
                    return output;
                }
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                float3 normalWS = TransformObjectToWorldNormal(input.normalOS);
                positionWS += normalWS * (LineWidth(positionWS, input.color.r) + _OwnerPixels * PixelSize(positionWS, 1080.0) * input.color.r);
                positionWS -= GetWorldSpaceNormalizeViewDir(positionWS) * 0.8;
                output.positionCS = TransformWorldToHClip(positionWS);
                return output;
            }

            half4 OwnerFrag(OwnerVaryings input) : SV_Target
            {
                clip(input.width - 0.05);
                return half4(_OwnerColor.rgb, 1.0);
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
