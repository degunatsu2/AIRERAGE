// 紅葉の樹冠の葉の板（秋の森。2026-12-02 の要望: 見た目がポリゴンすぎる。docs/16 6.16）。葉の房の絵（tools/assets/leaf_atlas.py）を貼った
// 小さな板を樹冠の塊の中に何枚も重ねる、ゲームでよく使う葉の描き方。
// - 絵の不透明度が _Cutoff より小さい所は描かない（葉の形に切り抜く）。裏も描く。
// - 法線は板の向きではなく塊の中心から外向き（作る側が頂点に入れる）なので、樹冠全体が 1 つの丸い塊のようにやわらかく陰になる。
// - 光の当たらない側も少し明るく（_Wrap）、日を背にした葉は透けて明るく光る（_Translucency。逆光の紅葉）。
// - 頂点の色: rgb は葉ごとの色のばらつき、a は塊の中の深さ（内側・下ほど暗い。環境光の陰）。
// - 風でゆっくり揺れる（_WindStrength。塊の外ほど大きく = 頂点の色の a が大きいほど）。
// 葉の形の影を落とす。影を受けるのは _ReceiveShadows が 1 の材質だけ（巨大な木の樹冠。奥の木々は受けない: 遠くの葉で影の
// 読み取りが乱れて、黒や紫の塊に見えた〈2026-12-02 のクラウドの撮影〉。奥の木々に影は要らない）。霧に溶ける。
Shader "Airerage/Foliage"
{
    Properties
    {
        _BaseMap ("Leaf atlas", 2D) = "white" {}
        _BaseColor ("Tint", Color) = (1, 1, 1, 1)
        _Cutoff ("Alpha cutoff", Range(0, 1)) = 0.45
        _Wrap ("Wrap lighting", Range(0, 1)) = 0.45
        _Translucency ("Translucency", Range(0, 3)) = 1.1
        _TransColor ("Translucency color", Color) = (1, 0.55, 0.2, 1)
        _AmbientBoost ("Ambient", Range(0, 3)) = 1.0
        _WindStrength ("Wind strength (m)", Range(0, 0.5)) = 0.08
        _WindSpeed ("Wind speed", Range(0, 5)) = 1.3
        _ReceiveShadows ("Receive shadows", Range(0, 1)) = 1
    }

    SubShader
    {
        Tags { "RenderType" = "TransparentCutout" "RenderPipeline" = "UniversalPipeline" "Queue" = "AlphaTest" }
        Cull Off

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _BaseColor;
            half _Cutoff;
            half _Wrap;
            half _Translucency;
            half4 _TransColor;
            half _AmbientBoost;
            float _WindStrength;
            float _WindSpeed;
            half _ReceiveShadows;
        CBUFFER_END

        TEXTURE2D(_BaseMap);
        SAMPLER(sampler_BaseMap);

        // 風の揺れ（ゆっくりした大きな揺れと、小さな葉のそよぎ）。weight は塊の外ほど大きい。
        float3 Sway(float3 positionWS, float weight)
        {
            float t = _Time.y * _WindSpeed;
            float phase = dot(positionWS, float3(0.31, 0.17, 0.23));
            float big = sin(t + phase) * 0.7 + sin(t * 0.43 + phase * 0.6) * 0.5;
            float small = sin(t * 3.7 + phase * 5.1) * 0.25;
            return float3(big + small, (big - small) * 0.35, small * 0.6) * _WindStrength * weight;
        }

        void ClipLeaf(float2 uv)
        {
            clip(SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv).a - _Cutoff);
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
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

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
                float2 uv : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                float3 normalWS : TEXCOORD2;
                half4 color : TEXCOORD3;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                positionWS += Sway(positionWS, input.color.a);
                output.positionWS = positionWS;
                output.positionCS = TransformWorldToHClip(positionWS);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                output.color = input.color;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                half4 leaf = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv);
                clip(leaf.a - _Cutoff);
                half3 albedo = leaf.rgb * _BaseColor.rgb * input.color.rgb;
                float3 n = normalize(input.normalWS);
                float3 v = normalize(GetWorldSpaceViewDir(input.positionWS));
                Light light = GetMainLight();
                half shadow = 1.0;
                if (_ReceiveShadows > 0.5)
                {
                    shadow = saturate(MainLightRealtimeShadow(TransformWorldToShadowCoord(input.positionWS)));
                }
                half ndl = dot(n, light.direction);
                half wrap = saturate((ndl + _Wrap) / (1.0 + _Wrap));
                half3 diffuse = albedo * light.color * wrap * lerp(0.35, 1.0, shadow);
                // 逆光で透ける葉（光の向きと視線が向かい合うほど明るい。塊の縁ほど強い）。
                half back = pow(saturate(dot(v, -light.direction)), 3.0);
                half rim = 1.0 - saturate(dot(n, v));
                half3 trans = albedo * _TransColor.rgb * light.color * back * (0.4 + rim) * _Translucency * lerp(0.5, 1.0, shadow);
                // 環境光（内側・下ほど暗い）。
                half ao = lerp(0.45, 1.0, input.color.a);
                half3 ambient = albedo * SampleSH(n) * _AmbientBoost * ao;
                half3 color = diffuse * lerp(0.7, 1.0, input.color.a) + trans + ambient;
                // 霧は画素ごとに求める（頂点で求めて受け渡すと、遠くの葉が黒ずみ紫に化けた。2026-12-02 のクラウドの撮影）。
                color = MixFog(max(color, 0.0), ComputeFogFactor(TransformWorldToHClip(input.positionWS).z));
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
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;
            float3 _LightPosition;

            struct ShadowAttributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                half4 color : COLOR;
                float2 uv : TEXCOORD0;
            };

            struct ShadowVaryings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            ShadowVaryings ShadowVert(ShadowAttributes input)
            {
                ShadowVaryings output;
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                positionWS += Sway(positionWS, input.color.a);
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
                output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                return output;
            }

            half4 ShadowFrag(ShadowVaryings input) : SV_Target
            {
                ClipLeaf(input.uv);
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

            struct DepthAttributes
            {
                float4 positionOS : POSITION;
                half4 color : COLOR;
                float2 uv : TEXCOORD0;
            };

            struct DepthVaryings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            DepthVaryings DepthVert(DepthAttributes input)
            {
                DepthVaryings output;
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                positionWS += Sway(positionWS, input.color.a);
                output.positionCS = TransformWorldToHClip(positionWS);
                output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                return output;
            }

            half DepthFrag(DepthVaryings input) : SV_Target
            {
                ClipLeaf(input.uv);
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
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Packing.hlsl"

            struct NormalsAttributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                half4 color : COLOR;
                float2 uv : TEXCOORD0;
            };

            struct NormalsVaryings
            {
                float4 positionCS : SV_POSITION;
                float3 normalWS : TEXCOORD0;
                float2 uv : TEXCOORD1;
            };

            NormalsVaryings NormalsVert(NormalsAttributes input)
            {
                NormalsVaryings output;
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                positionWS += Sway(positionWS, input.color.a);
                output.positionCS = TransformWorldToHClip(positionWS);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                return output;
            }

            half4 NormalsFrag(NormalsVaryings input) : SV_Target
            {
                ClipLeaf(input.uv);
                float3 normalWS = normalize(input.normalWS);
                #if defined(_GBUFFER_NORMALS_OCT)
                    float2 octNormalWS = PackNormalOctQuadEncode(normalWS);
                    float2 remappedOctNormalWS = saturate(octNormalWS * 0.5 + 0.5);
                    half3 packedNormalWS = PackFloat2To888(remappedOctNormalWS);
                    return half4(packedNormalWS, 0.0);
                #else
                    return half4(normalWS, 0.0);
                #endif
            }
            ENDHLSL
        }
    }

    FallBack Off
}
