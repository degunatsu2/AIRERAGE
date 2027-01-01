// 動物の毛と羽（docs/16 6.33。秋の森のカワウソ・鹿・アオサギ）。光の計算は PropLit と同じ URP の UniversalFragmentPBR（影・環境光・点の光・霧）。
// - 毛は「層」で表す（シェル法）: 網に、皮の面から毛先まで何枚も重ねた面が焼いてあり、頂点の色の赤が層の高さ（0 = 皮、1 = 毛先）。毛の粒の絵
//   （_StrandMap。2 組目の UV）の高さより高い所を透かすと、1 本ずつの毛が立って見える。根元は光が届かず暗く、先は明るい。
//   縁は画面の細かさに合わせてぼかす（MSAA のサンプルごとに切り抜く AlphaToMask）。遠くでは毛の粒が平均になり、体の線だけが残る。
// - _MaskMap: 赤 = くぼみの影、緑 = つや、青 = 毛の筋の明るさ。
// - 羽の板は _Cutoff で切り抜き、裏も描く（_Cull 0）。薄い羽は、後ろからの光をすこし通す（_Translucency）。
Shader "Airerage/AnimalFur"
{
    Properties
    {
        _BaseMap ("Base map (alpha: fur length / feather shape)", 2D) = "white" {}
        _MaskMap ("Mask (occlusion, smoothness, strand)", 2D) = "gray" {}
        _StrandMap ("Strand height", 2D) = "white" {}
        _Tint ("Tint", Color) = (1, 1, 1, 1)
        _RootDark ("Root darkness", Range(0, 1)) = 0.5
        _Sheen ("Fuzz on the silhouette", Range(0, 1)) = 0.25
        _Gloss ("Smoothness scale", Range(0, 1.5)) = 1
        _Cutoff ("Alpha cutoff (0 = fur)", Range(0, 1)) = 0
        _Translucency ("Light through (feathers)", Range(0, 1)) = 0
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Cull", Float) = 2
    }

    SubShader
    {
        Tags { "RenderType" = "TransparentCutout" "RenderPipeline" = "UniversalPipeline" "Queue" = "AlphaTest" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _Tint;
            half _RootDark;
            half _Sheen;
            half _Gloss;
            half _Cutoff;
            half _Translucency;
        CBUFFER_END

        TEXTURE2D(_BaseMap);
        SAMPLER(sampler_BaseMap);
        TEXTURE2D(_MaskMap);
        SAMPLER(sampler_MaskMap);
        TEXTURE2D(_StrandMap);
        SAMPLER(sampler_StrandMap);

        // 切り抜きの濃さ（1 = 描く）。皮の面（layer 0）はいつも描く。
        half Coverage(float2 uv, float2 strandUv, half layer, out half2 strand)
        {
            strand = SAMPLE_TEXTURE2D(_StrandMap, sampler_StrandMap, strandUv).rg;
            if (_Cutoff > 0.0)
            {
                half a = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv).a;
                return saturate((a - _Cutoff) / max(fwidth(a), 0.0001) + 0.5);
            }
            if (layer < 0.01)
            {
                return 1.0;
            }
            half h = strand.r - layer * 0.92;
            return saturate(h / max(fwidth(strand.r), 0.02) + 0.5);
        }

        // 影と奥行きは、皮と低い層だけ（毛先の層まで落とすと、毛の中が影のむらになる）。
        void ClipDepth(float2 uv, float2 strandUv, half layer)
        {
            clip(0.45 - layer);
            half2 strand;
            clip(Coverage(uv, strandUv, layer, strand) - 0.5);
        }
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Cull [_Cull]
            AlphaToMask On

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
                float2 strandUv : TEXCOORD1;
                half4 color : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float4 uv : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                float3 normalWS : TEXCOORD2;
                half2 layer : TEXCOORD3;
                float fogFactor : TEXCOORD4;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                VertexPositionInputs position = GetVertexPositionInputs(input.positionOS.xyz);
                output.positionCS = position.positionCS;
                output.positionWS = position.positionWS;
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.uv = float4(input.uv, input.strandUv);
                output.layer = input.color.rg;
                output.fogFactor = ComputeFogFactor(position.positionCS.z);
                return output;
            }

            half4 Frag(Varyings input, half facing : VFACE) : SV_Target
            {
                half layer = input.layer.x;
                half2 strand;
                half coverage = Coverage(input.uv.xy, input.uv.zw, layer, strand);
                clip(coverage - 0.02);
                half4 base = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv.xy);
                half4 mask = SAMPLE_TEXTURE2D(_MaskMap, sampler_MaskMap, input.uv.xy);
                bool feather = _Cutoff > 0.0;
                // 毛のある所の根元は暗い（皮の面も、上に毛があれば暗い）。
                half fur = feather ? 0.0 : saturate(base.a * 6.0) * input.layer.y;
                half deep = lerp(1.0, lerp(1.0 - _RootDark, 1.06, layer), fur);
                half hair = lerp(1.0, 0.90 + 0.20 * strand.g, fur * step(0.01, layer));
                half3 albedo = base.rgb * _Tint.rgb * deep * hair;

                float3 normalWS = normalize(input.normalWS) * (facing > 0.0 ? 1.0 : -1.0);
                float3 viewWS = GetWorldSpaceNormalizeViewDir(input.positionWS);

                SurfaceData surface = (SurfaceData)0;
                surface.albedo = albedo;
                surface.smoothness = saturate((feather ? 0.28 : mask.g) * _Gloss);
                surface.normalTS = half3(0, 0, 1);
                surface.occlusion = feather ? 1.0 : mask.r;
                surface.alpha = 1.0;

                InputData data = (InputData)0;
                data.positionWS = input.positionWS;
                data.normalWS = normalWS;
                data.viewDirectionWS = viewWS;
                data.shadowCoord = TransformWorldToShadowCoord(input.positionWS);
                data.fogCoord = input.fogFactor;
                data.bakedGI = SampleSH(normalWS);
                data.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);
                data.shadowMask = half4(1, 1, 1, 1);

                half4 color = UniversalFragmentPBR(data, surface);
                Light sun = GetMainLight();
                // 輪郭の毛の先は、光を含んで明るい。
                half rim = pow(1.0 - saturate(dot(normalWS, viewWS)), 3.0);
                color.rgb += albedo * rim * _Sheen * layer * (SampleSH(normalWS) * 1.5 + sun.color * saturate(dot(normalWS, sun.direction) + 0.3));
                color.rgb += base.rgb * sun.color * _Translucency * saturate(-dot(normalWS, sun.direction));
                color.rgb = MixFog(color.rgb, data.fogCoord);
                color.a = coverage;
                return color;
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
            Cull [_Cull]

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
                float2 uv : TEXCOORD0;
                float2 strandUv : TEXCOORD1;
                half4 color : COLOR;
            };

            struct ShadowVaryings
            {
                float4 positionCS : SV_POSITION;
                float4 uv : TEXCOORD0;
                half layer : TEXCOORD1;
            };

            ShadowVaryings ShadowVert(ShadowAttributes input)
            {
                ShadowVaryings output;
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
                output.uv = float4(input.uv, input.strandUv);
                output.layer = input.color.r;
                return output;
            }

            half4 ShadowFrag(ShadowVaryings input) : SV_Target
            {
                ClipDepth(input.uv.xy, input.uv.zw, input.layer);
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
            Cull [_Cull]

            HLSLPROGRAM
            #pragma vertex DepthVert
            #pragma fragment DepthFrag

            struct DepthAttributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                float2 strandUv : TEXCOORD1;
                half4 color : COLOR;
            };

            struct DepthVaryings
            {
                float4 positionCS : SV_POSITION;
                float4 uv : TEXCOORD0;
                half layer : TEXCOORD1;
            };

            DepthVaryings DepthVert(DepthAttributes input)
            {
                DepthVaryings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.uv = float4(input.uv, input.strandUv);
                output.layer = input.color.r;
                return output;
            }

            half DepthFrag(DepthVaryings input) : SV_Target
            {
                ClipDepth(input.uv.xy, input.uv.zw, input.layer);
                return 0;
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On
            Cull [_Cull]

            HLSLPROGRAM
            #pragma vertex NormalsVert
            #pragma fragment NormalsFrag

            struct NormalsAttributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
                float2 strandUv : TEXCOORD1;
                half4 color : COLOR;
            };

            struct NormalsVaryings
            {
                float4 positionCS : SV_POSITION;
                float4 uv : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                half layer : TEXCOORD2;
            };

            NormalsVaryings NormalsVert(NormalsAttributes input)
            {
                NormalsVaryings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.uv = float4(input.uv, input.strandUv);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.layer = input.color.r;
                return output;
            }

            half4 NormalsFrag(NormalsVaryings input) : SV_Target
            {
                ClipDepth(input.uv.xy, input.uv.zw, input.layer);
                return half4(NormalizeNormalPerPixel(input.normalWS), 0.0);
            }
            ENDHLSL
        }
    }
}
