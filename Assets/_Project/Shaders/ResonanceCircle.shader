// 魔法陣の線（docs/28 4 章）。線そのものをポリゴンで作るので、近くに寄っても縁が鋭い。
// メッシュの uv = (角度 0〜1, 半径 0〜1)、color.r = 白い芯の強さ、color.a = 明るさ。
// _Open を 0 → 1 にすると、一周なぞるように線が引かれていく（先端は白く光る）。_Fade を下げると、細かくちらついて消える。
Shader "Airerage/ResonanceCircle"
{
    Properties
    {
        _Color ("Color", Color) = (0.08, 0.85, 0.78, 1)
        _Open ("Open", Range(0, 1)) = 1
        _Fade ("Fade", Range(0, 1)) = 1
        _Glow ("Glow", Float) = 1.6
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent+20" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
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
                float _Open;
                float _Fade;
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
                half4 color : COLOR;
                float2 uv : TEXCOORD0;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.color = input.color;
                output.uv = input.uv;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float drawn = _Open * 1.12;
                float shown = smoothstep(drawn, drawn - 0.02, input.uv.x);
                float tip = smoothstep(drawn - 0.14, drawn, input.uv.x) * step(_Open, 0.999);
                float scan = 0.88 + 0.12 * sin(input.uv.y * 60.0 - _Time.y * 9.0);
                float alpha = input.color.a * shown * _Fade * scan;
                float white = saturate(input.color.r * 0.8 + tip);
                half3 colour = lerp(_Color.rgb * 1.05, half3(1, 1, 1) * _Glow, white);
                return half4(colour * alpha, alpha);
            }
            ENDHLSL
        }
    }

    FallBack Off
}
