// 背景の小物（受け取ったアセットのモデル。Kenney・KayKit・Quaternius）の材質（docs/15 6.57）。URP の Lit と同じ光の計算
// （UniversalFragmentPBR）で、色の絵・法線の絵・発光の絵をいつも使う（キーワードで切り替えない）。バッチモードで作った材質では
// URP の Lit の _EMISSION・_NORMALMAP のキーワードが保存されず、夜の窓が光らず法線の絵も効かなかったため。
// 絵がない所は既定の絵（色は白、法線は平ら、発光は黒）になるので、使わない絵は空のままでよい。
// _Cutoff が 0 より大きいと、色の絵の不透明度がそれより小さい所を描かない（デカール・葉の切り抜き）。_Cull 0 で裏も描く（葉の板）。
// 光は主の光と環境光（と追加の光）。影を受け、影を落とす。霧に溶ける。
// _WindowGrid が 1 のときは、発光の絵を「窓のある所」の印として使い、そこを 1 枚ずつの窓に分けてネオンの色で光らせる（夜のビル街の背景の
// ビル。2026-11-26 の要望: ビルに張り付いたネオンの四角を消し、代わりに窓をネオン発光）。窓は縦の面だけ、ワールドの大きさの格子
// （_WindowCell: 幅・階の高さ・横と縦の枠の割合）で、窓ごとに点いている・消えている・明るさが違う。色はビルごと（モデルの位置で選ぶ
// ネオンの 6 色）で、ところどころ暖かい白。遠くで窓が細かくなったら平均の明るさにする（ちらつかない）。_WindowMaskAll が 1 なら
// 発光の絵を見ずに全部の縦の面を窓にする（箱のビル）。
Shader "Airerage/PropLit"
{
    Properties
    {
        _BaseMap ("Base map", 2D) = "white" {}
        _BaseColor ("Base color", Color) = (1, 1, 1, 1)
        [Normal] _BumpMap ("Normal map", 2D) = "bump" {}
        _BumpScale ("Normal scale", Float) = 1
        _EmissionMap ("Emission map", 2D) = "black" {}
        [HDR] _EmissionColor ("Emission color", Color) = (0, 0, 0, 1)
        _Smoothness ("Smoothness", Range(0, 1)) = 0.3
        _Metallic ("Metallic", Range(0, 1)) = 0
        _Cutoff ("Alpha cutoff (0 = off)", Range(0, 1)) = 0
        _WindowGrid ("Neon windows (0 = off)", Float) = 0
        _WindowCell ("Window cell (width, height, frame x, frame y)", Vector) = (2.4, 3.4, 0.12, 0.16)
        _WindowBoost ("Window brightness", Float) = 2.2
        _WindowMaskAll ("Windows on all vertical faces", Float) = 0
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Cull", Float) = 2
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _BaseColor;
            half _BumpScale;
            half4 _EmissionColor;
            half _Smoothness;
            half _Metallic;
            half _Cutoff;
            half _WindowGrid;
            float4 _WindowCell;
            half _WindowBoost;
            half _WindowMaskAll;
        CBUFFER_END

        TEXTURE2D(_BaseMap);
        SAMPLER(sampler_BaseMap);

        // 切り抜き（_Cutoff が 0 なら何もしない）。
        void ClipAlpha(float2 uv)
        {
            if (_Cutoff > 0.0)
            {
                clip(SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv).a * _BaseColor.a - _Cutoff);
            }
        }
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Cull [_Cull]

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            // PC の描き方は Forward+。点の光は、このキーワードがないと背景の小物に届かない（2026-12-08。URP の Lit と同じ）。
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_BumpMap);
            SAMPLER(sampler_BumpMap);
            TEXTURE2D(_EmissionMap);
            SAMPLER(sampler_EmissionMap);

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float4 tangentOS : TANGENT;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                float3 normalWS : TEXCOORD2;
                float4 tangentWS : TEXCOORD3;
                float fogFactor : TEXCOORD4;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            float WindowHash(float2 v)
            {
                return frac(sin(dot(v, float2(127.1, 311.7))) * 43758.5453);
            }

            // ビルごとのネオンの色（背景の夜の明かりと同じ 6 色）。
            half3 NeonPalette(float pick)
            {
                if (pick < 0.22) return half3(1.0, 0.8, 0.48);
                if (pick < 0.36) return half3(0.72, 0.88, 1.0);
                if (pick < 0.54) return half3(1.0, 0.28, 0.86);
                if (pick < 0.72) return half3(0.22, 0.95, 1.0);
                if (pick < 0.88) return half3(0.66, 0.36, 1.0);
                return half3(1.0, 0.58, 0.16);
            }

            // 窓のある所（mask）を、1 枚ずつの窓に分けて光らせる。
            half3 NeonWindows(float3 positionWS, float3 normalWS, half mask)
            {
                if (mask <= 0.002 || abs(normalWS.y) > 0.6)
                {
                    return 0;
                }
                float3 origin = UNITY_MATRIX_M._m03_m13_m23;
                float building = WindowHash(origin.xz * 0.173 + 3.1);
                bool sideX = abs(normalWS.x) > abs(normalWS.z);
                float along = sideX ? positionWS.z - origin.z : positionWS.x - origin.x;
                float face = sideX ? (normalWS.x > 0 ? 1.0 : 2.0) : (normalWS.z > 0 ? 3.0 : 4.0);
                // 原点の高さを格子の真ん中にする（細長い板の窓の列を、1 つの格子に収める）。
                float2 p = float2(along, positionWS.y - origin.y) / _WindowCell.xy + 0.5;
                float2 cell = floor(p);
                float2 f = frac(p);
                // 窓ごとの点き方は、格子の場所・面・ビル・板の高さ（1 段ずつの窓の帯の板は高さが違う）で決める（2026-11-30 の要望:
                // 足場のビルの窓の帯が階ごとに同じ並びで整いすぎ）。消えている・薄暗い・明るいの 3 通り、明るさもばらつく。
                float row = floor(origin.y * 1.7 + 0.5);
                float2 key = cell + face * 17.31 + building * 91.7 + float2(row * 7.13, row * 3.71);
                float h = WindowHash(key);
                float shade = WindowHash(key.yx * 1.31 + 5.7);
                float lit = h < 0.34 ? 0.012 : h < 0.52 ? lerp(0.18, 0.4, shade) : lerp(0.6, 1.2, shade);
                float2 w = fwidth(p);
                float2 inside = smoothstep(_WindowCell.zw - w, _WindowCell.zw + w, f) * smoothstep(_WindowCell.zw - w, _WindowCell.zw + w, 1.0 - f);
                float frame = inside.x * inside.y;
                // 遠くで窓が画面の数ピクセルより小さくなったら、平均の明るさに寄せる。
                float far = saturate(max(w.x, w.y) * 2.0 - 0.5);
                float average = 0.49 * (1.0 - 2.0 * _WindowCell.z) * (1.0 - 2.0 * _WindowCell.w);
                float value = lerp(lit * frame, average, far);
                half3 neon = NeonPalette(building);
                // 色はビルのネオンの色が多めで、ところどころ暖かい白・白っぽい青、少しだけほかのネオンの色。
                float pick = WindowHash(key * 1.7 + 2.3);
                half3 color = pick < 0.2 ? half3(1.0, 0.84, 0.6) : pick < 0.3 ? half3(0.78, 0.9, 1.0) : pick < 0.38 ? NeonPalette(frac(building + 0.37)) : neon;
                return color * value * mask * _WindowBoost;
            }

            Varyings Vert(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);
                VertexPositionInputs position = GetVertexPositionInputs(input.positionOS.xyz);
                VertexNormalInputs normal = GetVertexNormalInputs(input.normalOS, input.tangentOS);
                output.positionCS = position.positionCS;
                output.positionWS = position.positionWS;
                output.normalWS = normal.normalWS;
                real sign = input.tangentOS.w * GetOddNegativeScale();
                output.tangentWS = float4(normal.tangentWS, sign);
                output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                output.fogFactor = ComputeFogFactor(position.positionCS.z);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                ClipAlpha(input.uv);
                half4 albedo = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv) * _BaseColor;
                half3 normalTS = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, input.uv), _BumpScale);

                SurfaceData surface = (SurfaceData)0;
                surface.albedo = albedo.rgb;
                surface.metallic = _Metallic;
                surface.smoothness = _Smoothness;
                surface.normalTS = normalTS;
                half3 emissionSample = SAMPLE_TEXTURE2D(_EmissionMap, sampler_EmissionMap, input.uv).rgb;
                surface.emission = emissionSample * _EmissionColor.rgb;
                if (_WindowGrid > 0.0)
                {
                    half mask = _WindowMaskAll > 0.0 ? 1.0 : saturate(max(emissionSample.r, max(emissionSample.g, emissionSample.b)) * 2.0 - 0.2);
                    surface.emission = NeonWindows(input.positionWS, normalize(input.normalWS), mask);
                }
                surface.occlusion = 1.0;
                surface.alpha = 1.0;

                float3 bitangent = input.tangentWS.w * cross(input.normalWS, input.tangentWS.xyz);
                half3x3 tangentToWorld = half3x3(input.tangentWS.xyz, bitangent, input.normalWS);
                InputData data = (InputData)0;
                data.positionWS = input.positionWS;
                data.normalWS = NormalizeNormalPerPixel(TransformTangentToWorld(normalTS, tangentToWorld));
                data.viewDirectionWS = GetWorldSpaceNormalizeViewDir(input.positionWS);
                data.shadowCoord = TransformWorldToShadowCoord(input.positionWS);
                data.fogCoord = input.fogFactor;
                data.bakedGI = SampleSH(data.normalWS);
                data.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);
                data.shadowMask = half4(1, 1, 1, 1);

                half4 color = UniversalFragmentPBR(data, surface);
                color.rgb = MixFog(color.rgb, data.fogCoord);
                color.a = 1.0;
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
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;
            float3 _LightPosition;

            struct ShadowAttributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct ShadowVaryings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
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
                output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                return output;
            }

            half4 ShadowFrag(ShadowVaryings input) : SV_Target
            {
                ClipAlpha(input.uv);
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
            #pragma multi_compile_instancing

            struct DepthAttributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct DepthVaryings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            DepthVaryings DepthVert(DepthAttributes input)
            {
                DepthVaryings output;
                UNITY_SETUP_INSTANCE_ID(input);
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                return output;
            }

            half DepthFrag(DepthVaryings input) : SV_Target
            {
                ClipAlpha(input.uv);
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
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Packing.hlsl"

            struct NormalsAttributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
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
                UNITY_SETUP_INSTANCE_ID(input);
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                return output;
            }

            half4 NormalsFrag(NormalsVaryings input) : SV_Target
            {
                ClipAlpha(input.uv);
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
