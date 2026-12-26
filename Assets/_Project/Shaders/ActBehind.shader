// キャラクターのすぐ後ろに描く、平らな色の図形の演出（ActBackdrop。命中の星など。docs/15 6.81）。
// 地形・背景を全部描いた後、キャラクターを描く前に、いつも上に塗る（ZTest Always）。奥行きは、遊ぶ面の少し奥の面の値を書くので、
// 後から描く空・背景の光に消されず、キャラクターとその手前の光は、この上に描かれる。
Shader "Airerage/ActBehind"
{
    SubShader
    {
        // 不透明の物のいちばん最後（キャラクターの部品は sortingOrder が 1 なので、この後になる。ActBackdrop.CharacterOrder）。
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry+499" "IgnoreProjector" = "True" }

        Pass
        {
            Name "ForwardUnlit"
            Tags { "LightMode" = "UniversalForward" }
            Cull Off
            ZWrite On
            ZTest Always

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                half4 color : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                half4 color : COLOR;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                // 頂点の色は、画面の色（sRGB）で入っている。
                output.color = half4(SRGBToLinear(input.color.rgb), input.color.a);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                clip(input.color.a - 0.5h);
                return half4(input.color.rgb, 1.0h);
            }
            ENDHLSL
        }
    }
}
