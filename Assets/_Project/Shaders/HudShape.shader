// 試合中の表示（OnGUI）の、平らな色の図形（HudCanvas。docs/15 6.84）。頂点の色をそのまま塗る。
// OnGUI は画面へ sRGB の値のまま描かれる（線形の変換をしない）ので、色も直さない。
Shader "Airerage/HudShape"
{
    Properties
    {
        _Fade ("Fade", Float) = 1
    }

    SubShader
    {
        Tags { "Queue" = "Overlay" "IgnoreProjector" = "True" "RenderType" = "Transparent" }

        Pass
        {
            Cull Off
            ZWrite Off
            ZTest Always
            Blend SrcAlpha OneMinusSrcAlpha

            CGPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "UnityCG.cginc"

            float _Fade;

            struct Attributes
            {
                float4 vertex : POSITION;
                fixed4 color : COLOR;
            };

            struct Varyings
            {
                float4 vertex : SV_POSITION;
                fixed4 color : COLOR;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.vertex = UnityObjectToClipPos(input.vertex);
                output.color = fixed4(input.color.rgb, input.color.a * _Fade);
                return output;
            }

            fixed4 Frag(Varyings input) : SV_Target
            {
                return input.color;
            }
            ENDCG
        }
    }
}
