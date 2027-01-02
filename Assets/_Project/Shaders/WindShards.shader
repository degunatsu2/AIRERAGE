// 風に散る小さなかけら（docs/28 3 章）。1 つのメッシュに何枚も入れておき、頂点シェーダーで 1 枚ずつ飛ばす。
// 頂点: positionOS = かけらの中の形、uv = 飛ぶ向き（単位ベクトル）、color = (速さ, 大きさ, 回り方, 出る順)。
// _Age を 0 → 1 にすると、飛び出して遅くなりながら縮んで消える。
Shader "Airerage/WindShards"
{
    Properties
    {
        _Light ("Light", Color) = (0.9, 1, 0.95, 1)
        _Mid ("Mid", Color) = (0.1, 0.85, 0.78, 1)
        _Age ("Age", Range(0, 1)) = 0
        _Reach ("Reach (m), size (m), start radius (m), spread toward +x", Vector) = (2, 0.12, 0.3, 0)
        _Drift ("Drift (m, world)", Vector) = (0, 0, 0, 0)
        _Glow ("Glow", Float) = 1.8
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent+12" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Blend One OneMinusSrcAlpha
        ZWrite Off
        Cull Off

        Pass
        {
            Name "ForwardUnlit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Light;
                half4 _Mid;
                float _Age;
                float4 _Reach;
                float4 _Drift;
                float _Glow;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                half4 color : COLOR;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                half3 color : COLOR;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                // 1 枚ずつ、少しずつ遅れて出る。
                float age = saturate((_Age - input.color.a * 0.25) / 0.75);
                float2 toward = normalize(lerp(input.uv, float2(1.0, input.uv.y * 0.45), saturate(_Reach.w)));
                float go = 1.0 - (1.0 - age) * (1.0 - age) * (1.0 - age);
                float size = _Reach.y * (0.45 + input.color.g) * saturate(age * 14.0) * (1.0 - age) ;
                float turn = input.color.b * 6.2832 + age * (input.color.b - 0.5) * 14.0;
                float s = sin(turn);
                float c = cos(turn);
                float2 leaf = input.positionOS.xy;
                // 飛ぶ向きへ細長くする（速い間ほど長い）。
                leaf = float2(leaf.x * c - leaf.y * s, (leaf.x * s + leaf.y * c) * (0.35 + 0.65 * abs(cos(turn * 0.7))));
                float2 along = toward * dot(leaf, toward) * (1.0 + 1.8 * (1.0 - go));
                float2 side = leaf - toward * dot(leaf, toward);
                float2 offset = toward * (_Reach.z + _Reach.x * (0.35 + input.color.r) * go) + (along + side) * size;
                float3 world = TransformObjectToWorld(float3(offset, 0.0)) + _Drift.xyz * go;
                output.positionCS = TransformWorldToHClip(world);
                half white = smoothstep(0.45, 0.55, input.color.r);
                output.color = lerp(_Mid.rgb * 1.15, _Light.rgb * _Glow, white);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                return half4(input.color, 1.0);
            }
            ENDHLSL
        }
    }

    FallBack Off
}
