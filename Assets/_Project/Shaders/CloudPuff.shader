// 立体の雲のかたまり（ビル街の雲海。2026-11-26 の要望: 平らな板の雲は Z・Y の平面に見えて不自然なので、横幅と縦幅のある立体の雲に）。
// 形はエディタで作った網（CityClouds: 球をなめらかにつないだ積雲。底は平ら）。ここでは光と縁だけを決める:
// - 光: 主の光の向きに対する包み込む明るさ（wrap。雲は光を通して散らすので、影の側も真っ暗にしない）。かたまりの上ほど明るく、
//   底ほど影の色（頂点の色 r: かたまりの中の高さ）。くぼみは暗く（頂点の色 g: 外への開け具合）。細かいもこもこは 3D の雑音で明暗を付ける。
// - 縁: 視線に対して横を向いた所ほど透かす（柔らかい輪郭。雑音で縁を少し崩す）。光の向こうから見ると縁が明るく光る（シルバーライニング）。
// - 夜: 下からの街の明かり（_GlowColor）を底の方に。
// - 遠くは霧に溶ける（Unity の霧）。カメラのすぐ近くは透かす（雲の中に入ったときに板が見えないように）。
// 深度は書かない（透明。網の三角形は奥から手前の順に並べてあるので、手前のこぶが奥のこぶの上に重なる）。
// 2026-11-30 の要望（厚みはそのままで、前の平らな雲のような煙の見た目に。輪郭がはっきりしすぎ）: 縁をもこもこの雑音で大きく崩して
// 透かし、さらに法線の向きへ少しふくらませた薄い殻（_HaloWidth）を先に描く。殻は雑音で切れ切れの、外ほど薄いもやで、かたまりの輪郭を
// 煙のようにぼかす（URP は SRPDefaultUnlit の pass を UniversalForward の前に描く）。
Shader "Airerage/CloudPuff"
{
    Properties
    {
        _TopColor ("Lit color", Color) = (1, 0.99, 0.97, 1)
        _ShadeColor ("Shade color", Color) = (0.6, 0.68, 0.8, 1)
        _GlowColor ("Glow from below (night)", Color) = (0, 0, 0, 1)
        _Opacity ("Opacity", Range(0, 1)) = 0.97
        _Softness ("Edge softness", Range(0.01, 1)) = 0.35
        _Wrap ("Light wrap", Range(0, 1)) = 0.55
        _DetailScale ("Detail noise scale", Float) = 0.12
        _DetailStrength ("Detail strength", Range(0, 1)) = 0.35
        _Lining ("Silver lining", Range(0, 2)) = 0.6
        _Drift ("Detail drift (xyz per second)", Vector) = (0.4, 0, 0.15, 0)
        _NearFade ("Fade near the camera (m)", Float) = 12
        _Erode ("Edge erosion by noise", Range(0, 1)) = 0.45
        _HaloWidth ("Halo shell width (m)", Float) = 2.5
        _HaloOpacity ("Halo opacity", Range(0, 1)) = 0.45
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent-20" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _TopColor;
            half4 _ShadeColor;
            half4 _GlowColor;
            half _Opacity;
            half _Softness;
            half _Wrap;
            float _DetailScale;
            half _DetailStrength;
            half _Lining;
            float4 _Drift;
            float _NearFade;
            half _Erode;
            float _HaloWidth;
            half _HaloOpacity;
        CBUFFER_END

        struct Attributes
        {
            float4 positionOS : POSITION;
            float3 normalOS : NORMAL;
            half4 color : COLOR;
            UNITY_VERTEX_INPUT_INSTANCE_ID
        };

        struct Varyings
        {
            float4 positionCS : SV_POSITION;
            float3 positionWS : TEXCOORD0;
            float3 normalWS : TEXCOORD1;
            half4 color : TEXCOORD2;
            float fogFactor : TEXCOORD3;
            UNITY_VERTEX_INPUT_INSTANCE_ID
        };

        float Hash3(float3 p)
        {
            p = frac(p * 0.3183099 + 0.1);
            p *= 17.0;
            return frac(p.x * p.y * p.z * (p.x + p.y + p.z));
        }

        float Noise3(float3 x)
        {
            float3 i = floor(x);
            float3 f = frac(x);
            f = f * f * (3.0 - 2.0 * f);
            return lerp(lerp(lerp(Hash3(i + float3(0, 0, 0)), Hash3(i + float3(1, 0, 0)), f.x),
                             lerp(Hash3(i + float3(0, 1, 0)), Hash3(i + float3(1, 1, 0)), f.x), f.y),
                        lerp(lerp(Hash3(i + float3(0, 0, 1)), Hash3(i + float3(1, 0, 1)), f.x),
                             lerp(Hash3(i + float3(0, 1, 1)), Hash3(i + float3(1, 1, 1)), f.x), f.y), f.z);
        }

        // もこもこ（盛り上がった丸い粒が重なった模様）: 絶対値の雑音を 3 段重ねる。
        float Billow(float3 p)
        {
            float sum = 0.0;
            float amplitude = 0.55;
            for (int i = 0; i < 3; i++)
            {
                sum += (1.0 - abs(Noise3(p) * 2.0 - 1.0)) * amplitude;
                p = p * 2.07 + 13.1;
                amplitude *= 0.5;
            }
            return sum / 0.9625;
        }

        Varyings VertCommon(Attributes input, float inflate)
        {
            Varyings output = (Varyings)0;
            UNITY_SETUP_INSTANCE_ID(input);
            UNITY_TRANSFER_INSTANCE_ID(input, output);
            float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
            float3 normalWS = TransformObjectToWorldNormal(input.normalOS);
            // 殻は法線の向きへふくらませる（遠いほど少し広く。画面での幅をそろえる）。
            float distance = length(_WorldSpaceCameraPos - positionWS);
            positionWS += normalWS * inflate * (1.0 + distance * 0.004);
            output.positionCS = TransformWorldToHClip(positionWS);
            output.positionWS = positionWS;
            output.normalWS = normalWS;
            output.color = input.color;
            output.fogFactor = ComputeFogFactor(output.positionCS.z);
            return output;
        }

        // 雲の色（光・影・くぼみ・もこもこ・シルバーライニング・夜の下からの明かり）。
        half3 CloudColor(float3 n, float3 v, half4 vertexColor, float detail)
        {
            Light light = GetMainLight();
            float3 l = light.direction;
            float wrap = saturate((dot(n, l) + _Wrap) / (1.0 + _Wrap));
            float height = vertexColor.r;
            float open = vertexColor.g;
            float lit = wrap * lerp(0.55, 1.0, height) * lerp(0.55, 1.0, open);
            lit *= lerp(1.0 - _DetailStrength, 1.0, detail);
            lit = saturate(lit + saturate(n.y) * 0.25 * height);
            half3 color = lerp(_ShadeColor.rgb, _TopColor.rgb, lit);
            float facing = saturate(dot(n, v));
            float behind = pow(saturate(dot(-v, l)), 3.0);
            color += _TopColor.rgb * _Lining * behind * pow(1.0 - facing, 2.0);
            color += _GlowColor.rgb * (1.0 - height) * (0.6 + 0.4 * saturate(-n.y));
            return color;
        }
        ENDHLSL

        // 煙の殻（かたまりの輪郭のまわりの、切れ切れで外ほど薄いもや）。かたまりの本体より先に描く。
        Pass
        {
            Name "CloudHalo"
            Tags { "LightMode" = "SRPDefaultUnlit" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Back

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #pragma multi_compile_instancing

            Varyings Vert(Attributes input)
            {
                return VertCommon(input, _HaloWidth);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                float3 n = normalize(input.normalWS);
                float3 toCamera = _WorldSpaceCameraPos - input.positionWS;
                float distance = length(toCamera);
                float3 v = toCamera / max(distance, 0.001);
                float detail = Billow(input.positionWS * _DetailScale * 0.8 + _Drift.xyz * _Time.y * 1.3 + 7.7);
                float facing = saturate(dot(n, v));
                // 外ほど薄く、雑音で切れ切れに（煙のちぎれ）。
                float wisp = smoothstep(0.35, 0.85, detail);
                float alpha = _HaloOpacity * smoothstep(0.0, 0.75, facing) * wisp;
                alpha *= saturate((distance - _NearFade * 0.4) / max(_NearFade, 0.001));
                half3 color = CloudColor(n, v, input.color, detail);
                color = MixFog(color, input.fogFactor);
                return half4(color, alpha);
            }
            ENDHLSL
        }

        Pass
        {
            Name "CloudPuff"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Back

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #pragma multi_compile_instancing

            Varyings Vert(Attributes input)
            {
                return VertCommon(input, 0.0);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                float3 n = normalize(input.normalWS);
                float3 toCamera = _WorldSpaceCameraPos - input.positionWS;
                float distance = length(toCamera);
                float3 v = toCamera / max(distance, 0.001);
                float detail = Billow(input.positionWS * _DetailScale + _Drift.xyz * _Time.y);
                half3 color = CloudColor(n, v, input.color, detail);
                // 柔らかい縁: 横を向いた所ほど透かし、もこもこの雑音で縁を大きく崩す（煙のような輪郭）。
                float facing = saturate(dot(n, v));
                float edge = smoothstep(0.0, _Softness, facing - (0.5 - detail) * _Erode);
                float near = saturate((distance - _NearFade * 0.4) / max(_NearFade, 0.001));
                half alpha = _Opacity * edge * near;
                color = MixFog(color, input.fogFactor);
                return half4(color, alpha);
            }
            ENDHLSL
        }
    }
}
