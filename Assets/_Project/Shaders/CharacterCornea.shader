// 人のキャラクターの目の角膜（docs/26 4 章）。凹んだ虹彩の手前に、まぶたの間をふさぐ透明でふくらんだ面を置き、光沢だけを重ねる。
// - 面をかすめて見る所（横から見たとき、まぶたのふち）: うっすら青白い映り込み（_Rim）。
// - 主の光の照り返し: 小さく鋭い光（_Gloss）。どちらも足して _Limit までにして、瞳の絵を隠さない。
// 虹彩は奥、この面は手前にあるので、見る向きで両者がずれ、ガラス玉のような奥行きが出る。式は tools/characters/storm_runner の scene.py の cornea と同じ。
Shader "Airerage/CharacterCornea"
{
    Properties
    {
        _Tint ("Reflection color", Color) = (0.94, 0.98, 1, 1)
        _Rim ("Grazing reflection", Range(0, 1)) = 0.12
        _Gloss ("Light glint", Range(0, 1)) = 0.35
        _Sharpness ("Glint sharpness", Range(8, 1024)) = 420
        _Limit ("Strongest reflection", Range(0, 1)) = 0.6
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent" }

        Pass
        {
            Name "Cornea"
            Tags { "LightMode" = "UniversalForward" }
            Blend One OneMinusSrcAlpha
            ZWrite Off
            Cull Back

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Tint;
                half _Rim;
                half _Gloss;
                float _Sharpness;
                half _Limit;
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

            Varyings Vert(Attributes input)
            {
                Varyings output;
                VertexPositionInputs p = GetVertexPositionInputs(input.positionOS.xyz);
                output.positionCS = p.positionCS;
                output.positionWS = p.positionWS;
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.fogFactor = ComputeFogFactor(p.positionCS.z);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float3 n = normalize(input.normalWS);
                float3 v = GetWorldSpaceNormalizeViewDir(input.positionWS);
                Light light = GetMainLight();
                half grazing = 1.0 - saturate(dot(n, v));
                float3 h = SafeNormalize(light.direction + v);
                half glint = saturate(4.0 * pow(saturate(dot(n, h)), _Sharpness));
                half amount = min(grazing * grazing * grazing * _Rim + glint * _Gloss, _Limit);
                return half4(MixFog(_Tint.rgb, input.fogFactor) * amount, amount);
            }
            ENDHLSL
        }
    }
}
