// やわらかい光の玉と、細い十字のきらめき（docs/28 4 章）。中心が (0.5, 0.5) の板に貼る。
Shader "Airerage/ResonanceGlow"
{
    Properties
    {
        _Color ("Color", Color) = (0.08, 0.85, 0.78, 1)
        _Strength ("Strength", Range(0, 2)) = 1
        _Star ("Star", Range(0, 1)) = 0
        _Core ("Hot centre", Range(0, 1)) = 1
        _Cover ("Cover (how much it hides what is behind)", Range(0, 1)) = 0.3
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent+14" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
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
                half4 _Color;
                float _Strength;
                float _Star;
                float _Cover;
                float _Core;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.uv = input.uv * 2.0 - 1.0;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float2 p = input.uv;
                float r = length(p);
                float edge = saturate(1.0 - r);
                float ball = edge * edge * (0.45 + 0.55 * edge) * (1.0 + 3.0 * _Core * exp(-r * 14.0));
                float2 q = abs(p);
                float star = (exp(-q.y * 46.0) * saturate(1.0 - q.x) + exp(-q.x * 46.0) * saturate(1.0 - q.y)) * edge;
                float light = (ball + star * _Star * 1.4) * _Strength;
                half3 colour = lerp(_Color.rgb, half3(1, 1, 1), saturate(light - 0.75));
                return half4(colour * light, saturate(light) * _Cover);
            }
            ENDHLSL
        }
    }

    FallBack Off
}
