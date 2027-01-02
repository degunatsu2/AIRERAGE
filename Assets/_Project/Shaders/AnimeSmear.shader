// 速く振った手足の「オバケ」（LimbSmear・SmearShape。docs/26 8.8）。手描きの絵のように、光を受けない平らな色で塗る。
// 頂点の色は画面の色（sRGB）。UV は輪郭線を押し出す向き（長さ 1。輪郭線でない頂点は 0）で、太さは実寸の _LineWidth と、
// 画面の _LinePixels の太い方（遠くのカメラでも、体の輪郭線と同じように見える）。
// 画面での位置は手足と同じ奥行きで決め、書く奥行きだけを _Behind（m）奥にする（体のどこよりも後ろに隠れ、カメラが近くても手足からずれない）。
Shader "Airerage/AnimeSmear"
{
    Properties
    {
        _LineWidth ("Outline width (m)", Float) = 0.006
        _LinePixels ("Outline minimum (pixels)", Float) = 1.1
        _Behind ("Drawn this far behind the limb (m)", Float) = 1.1
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" "IgnoreProjector" = "True" }

        Pass
        {
            Name "ForwardUnlit"
            Tags { "LightMode" = "UniversalForward" }
            Cull Off
            ZWrite On
            ZTest LEqual

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _LineWidth;
                float _LinePixels;
                float _Behind;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                half4 color : COLOR;
                float2 push : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                half4 color : COLOR;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                float3 position = TransformObjectToWorld(input.positionOS.xyz);
                // この奥行きでの、画面の 1 ピクセルの大きさ（m）。
                float pixel = 2.0 * abs(TransformWorldToHClip(position).w) / (_ScreenParams.y * abs(UNITY_MATRIX_P._m11));
                position.xy += input.push * max(_LineWidth, _LinePixels * pixel);
                output.positionCS = TransformWorldToHClip(position);
                float4 back = TransformWorldToHClip(position + normalize(position - GetCameraPositionWS()) * _Behind);
                output.positionCS.z = back.z / back.w * output.positionCS.w;
                output.color = half4(SRGBToLinear(input.color.rgb), 1.0h);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                return input.color;
            }
            ENDHLSL
        }
    }
}
