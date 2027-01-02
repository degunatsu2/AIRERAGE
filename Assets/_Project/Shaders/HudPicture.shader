// 別のカメラが透明な背景に描いた絵（SelectModelStage の RenderTexture）を、OnGUI の上に重ねる（試合の結果の 3D モデル。HudCanvas.Picture。docs/15 6.85）。
// 絵の色にはもう不透明度が掛かっている（Airerage/UiPremultiplied と同じ）。OnGUI は画面へ sRGB の値のまま描かれる（線形の変換をしない）ので、
// 読むときに線形になった色を sRGB の値に戻す。戻すときは不透明度を外してから（掛けたまま戻すと、ふちが明るくにじむ）。
Shader "Airerage/HudPicture"
{
    Properties
    {
        [NoScaleOffset] _MainTex ("Texture", 2D) = "white" {}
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
            Blend One OneMinusSrcAlpha

            CGPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float _Fade;

            struct Attributes
            {
                float4 vertex : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 vertex : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.vertex = UnityObjectToClipPos(input.vertex);
                output.uv = input.uv;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                half4 color = tex2D(_MainTex, input.uv);
                // 光を足すだけの所（不透明度が色より小さい）は、色の明るさで割る。
                half cover = max(color.a, max(color.r, max(color.g, color.b)));
                half3 rgb = cover > 0.0001h ? color.rgb / cover : half3(0, 0, 0);
                #ifndef UNITY_COLORSPACE_GAMMA
                rgb = LinearToGammaSpace(rgb);
                #endif
                return half4(rgb * cover, color.a) * _Fade;
            }
            ENDCG
        }
    }
}
