// ビル街（SKYLINE）の足場のビルのガラスのカーテンウォール（2026-12-09。古いステージのブラッシュアップの第 3 弾。docs/16 6.23）。
// 板ガラスは 1 枚ずつ（ワールドの大きさの格子 _Cell: 柱の間隔〈方立の間隔〉・階の高さ。格子の原点は物体の原点）:
// - 昼: 空と街の映り込み。見る向きを面で跳ね返した向きの高さで、上は空（天頂の色〜地平の色）、地平のすぐ上は映り込んだ街の
//   ビルの影、下は地上の街の暗い色。板は 1 枚ずつわずかに傾き、真ん中が少しふくらむ（強化ガラスのゆがみ〈ロールウェーブ〉）ので、
//   板ごとに映り込みの明るさがずれ、太陽のきらめきも一部の板だけに出る。正面から見るほど中が透け（フレネル）、中は暗い事務所、
//   ところどころブラインドが下り、天井の照明の列がうっすら見える。階の下の帯（_Cell.z の割合）は中の見えない腰のガラス
//   （スパンドレル）。
// - 夜（_Night 1）: 窓ごとに点いている・消えている・明るさが違う（色はビルごとのネオンの色。PropLit の _WindowGrid と同じ決まり）。
//   夜空とネオンの街の映り込みを足す。
// 光は主の光のきらめきだけ（ガラスはほとんど陰にならない）。霧に溶ける。影は落とさない（ほかの模型〈Airerage/TerrainRock〉と同じ）。
Shader "Airerage/CurtainWall"
{
    Properties
    {
        _Cell ("Pane cell (bay width, floor height, spandrel fraction, -)", Vector) = (1.5, 4, 0.28, 0)
        _ZenithColor ("Reflected zenith", Color) = (0.32, 0.5, 0.8, 1)
        _HorizonColor ("Reflected horizon", Color) = (0.72, 0.8, 0.9, 1)
        _CityColor ("Reflected skyline", Color) = (0.42, 0.48, 0.58, 1)
        _GroundColor ("Reflected ground", Color) = (0.12, 0.14, 0.18, 1)
        _InteriorColor ("Interior", Color) = (0.05, 0.07, 0.1, 1)
        _SpandrelColor ("Spandrel backing", Color) = (0.07, 0.09, 0.12, 1)
        _BlindColor ("Blinds", Color) = (0.55, 0.57, 0.58, 1)
        _Reflectance ("Reflectance (facing)", Range(0, 1)) = 0.32
        _Wobble ("Pane tilt", Range(0, 0.3)) = 0.06
        _Pillow ("Pane bulge", Range(0, 0.2)) = 0.05
        _Blinds ("Blinds chance", Range(0, 1)) = 0.22
        _CeilingGlow ("Ceiling lights (day)", Range(0, 1)) = 0.12
        _SunGloss ("Sun glint", Float) = 3
        _Night ("Neon windows (0 = day)", Float) = 0
        _WindowBoost ("Window brightness", Float) = 2.2
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Cull Back

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _Cell;
                half4 _ZenithColor;
                half4 _HorizonColor;
                half4 _CityColor;
                half4 _GroundColor;
                half4 _InteriorColor;
                half4 _SpandrelColor;
                half4 _BlindColor;
                half _Reflectance;
                half _Wobble;
                half _Pillow;
                half _Blinds;
                half _CeilingGlow;
                half _SunGloss;
                half _Night;
                half _WindowBoost;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float fogFactor : TEXCOORD2;
            };

            float Hash(float2 v)
            {
                return frac(sin(dot(v, float2(127.1, 311.7))) * 43758.5453);
            }

            // ビルごとのネオンの色（PropLit の NeonPalette と同じ 6 色）。
            half3 NeonPalette(float pick)
            {
                if (pick < 0.22) return half3(1.0, 0.8, 0.48);
                if (pick < 0.36) return half3(0.72, 0.88, 1.0);
                if (pick < 0.54) return half3(1.0, 0.28, 0.86);
                if (pick < 0.72) return half3(0.22, 0.95, 1.0);
                if (pick < 0.88) return half3(0.66, 0.36, 1.0);
                return half3(1.0, 0.58, 0.16);
            }

            // 跳ね返した向きに映るもの（上は空、地平のすぐ上は街のビルの影、下は地上）。
            half3 Reflected(float3 r)
            {
                float e = r.y;
                float azimuth = atan2(r.x, r.z);
                // 映り込んだ街のビルの高さ（向きごとに違う。いくつかの高さの重ね）。
                float a = azimuth * 9.0;
                float skyline = 0.035 + 0.05 * Hash(floor(a).xx) + 0.06 * step(0.72, Hash(floor(a * 2.3).xx + 4.1)) * Hash(floor(a * 2.3).xx);
                half3 sky = lerp(_HorizonColor.rgb, _ZenithColor.rgb, pow(saturate(e * 1.4), 0.6));
                // 地平より下は向かいの街と、はるか下の地上（高い所から見下ろすので、遠くの地上は霞んで明るい）。
                half3 city = lerp(_CityColor.rgb, _GroundColor.rgb, saturate(-e * 1.5));
                half3 color = e > skyline ? sky : city;
                // 地平線の際は少しかすむ（遠くの霞）。
                color = lerp(color, _HorizonColor.rgb, 0.35 * saturate(1.0 - abs(e - skyline) * 30.0));
                return color;
            }

            Varyings Vert(Attributes input)
            {
                Varyings output;
                VertexPositionInputs position = GetVertexPositionInputs(input.positionOS.xyz);
                output.positionCS = position.positionCS;
                output.positionWS = position.positionWS;
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.fogFactor = ComputeFogFactor(position.positionCS.z);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float3 n = normalize(input.normalWS);
                float3 p = input.positionWS;
                float3 origin = UNITY_MATRIX_M._m03_m13_m23;
                bool sideX = abs(n.x) > abs(n.z);
                float along = sideX ? p.z - origin.z : p.x - origin.x;
                float face = sideX ? (n.x > 0 ? 1.0 : 2.0) : (n.z > 0 ? 3.0 : 4.0);
                // 格子は原点から: 横は柱の間隔ごと、縦は原点の高さ（屋上の床）から下へ階ごと。
                float2 g = float2(along / _Cell.x, (p.y - origin.y) / _Cell.y);
                float2 cell = floor(g);
                float2 f = frac(g);
                float building = Hash(origin.xz * 0.173 + 3.1);
                float2 key = cell + face * 17.31 + building * 91.7;
                float h1 = Hash(key);
                float h2 = Hash(key.yx * 1.31 + 5.7);
                float h3 = Hash(key * 1.7 + 2.3);

                // 板の傾きとふくらみ（板ごとの映り込みのずれ）。
                float3 tangent = sideX ? float3(0, 0, 1) : float3(1, 0, 0);
                float3 up = float3(0, 1, 0);
                float3 bent = n + tangent * ((h1 - 0.5) * _Wobble + (f.x - 0.5) * _Pillow)
                                + up * ((h2 - 0.5) * _Wobble + (f.y - 0.5) * _Pillow);
                bent = normalize(bent);
                float3 v = normalize(GetWorldSpaceViewDir(p));
                float3 r = reflect(-v, bent);
                float facing = saturate(dot(bent, v));
                half fresnel = _Reflectance + (1.0 - _Reflectance) * pow(1.0 - facing, 5.0);
                half3 mirror = Reflected(r);

                // 階の下の帯は中の見えない腰のガラス、上は事務所が透ける窓。
                bool spandrel = f.y < _Cell.z;
                float vision = saturate((f.y - _Cell.z) / max(1.0 - _Cell.z, 0.01));
                half3 body;
                half3 emission = 0;
                if (spandrel)
                {
                    body = _SpandrelColor.rgb * (0.85 + 0.3 * h3);
                }
                else
                {
                    body = _InteriorColor.rgb * (0.7 + 0.6 * h3);
                    // 天井の照明の列（窓の上の方にうっすら）。
                    float ceiling = smoothstep(0.82, 0.86, vision) * (1.0 - smoothstep(0.9, 0.94, vision));
                    body += ceiling * _CeilingGlow * step(0.3, h1) * half3(0.9, 0.95, 1.0);
                    // ところどころ下りたブラインド（上から。羽根の筋）。
                    float depth = lerp(0.25, 0.95, h2);
                    if (h3 < _Blinds && vision > 1.0 - depth)
                    {
                        float slat = 0.75 + 0.25 * step(0.5, frac(p.y * 22.0));
                        body = _BlindColor.rgb * slat * (0.8 + 0.3 * h1);
                    }
                    if (_Night > 0.0)
                    {
                        // 夜は窓ごとの明かり（色はビルごとのネオン。PropLit の _WindowGrid と同じ決まり）。事務所は階ごとに残業の
                        // 多い・少ないがあるので、点いている割合を階ごとに変える（明かりの横の帯ができる）。明かりは窓の内側
                        // （天井の照明が照らす奥の壁）だけで、縁は暗い。
                        float floorBias = Hash(float2(cell.y * 1.37 + face, building * 53.1));
                        float onChance = lerp(0.2, 0.75, floorBias);
                        float lit = h1 > onChance ? 0.0 : h2 < 0.35 ? lerp(0.1, 0.22, h3) : lerp(0.4, 0.8, h3);
                        float2 w = fwidth(g);
                        float inner = smoothstep(0.08, 0.14 + w.x, f.x) * smoothstep(0.08, 0.14 + w.x, 1.0 - f.x)
                                    * smoothstep(0.04, 0.12, vision) * smoothstep(0.06, 0.16, 1.0 - vision);
                        half3 neon = NeonPalette(building);
                        half3 tint = h3 < 0.18 ? half3(1.0, 0.84, 0.6) : h3 < 0.26 ? half3(0.78, 0.9, 1.0) : h3 < 0.32 ? NeonPalette(frac(building + 0.37)) : neon;
                        // 天井の照明に近い上ほど少し明るい。
                        emission = tint * lit * (0.12 + 0.88 * inner) * lerp(0.75, 1.1, vision) * _WindowBoost;
                        body *= 0.3;
                    }
                }

                half3 color = lerp(body, mirror, fresnel) + emission * (1.0 - fresnel * 0.5);
                // 太陽のきらめき（傾いた板の一部だけ。影の中では出ない）。
                Light light = GetMainLight(TransformWorldToShadowCoord(p));
                half glint = pow(saturate(dot(r, light.direction)), 600.0) * _SunGloss + pow(saturate(dot(r, light.direction)), 40.0) * 0.08 * _SunGloss;
                color += light.color * glint * light.shadowAttenuation * (1.0 - _Night);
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
            Cull Back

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
    }

    FallBack Off
}
