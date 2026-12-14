// アイテムの 3D モデルのガラスの部分（砂時計・瓶・シャボン玉など。docs/20 10 章）。頂点の色 RGB はガラスの色（sRGB）、A は不透明度。
// 半透明で重ねて描く（奥行きは書かない）。縁ほど濃く・白く（フレネル）、主の光の鋭いハイライトとスタジオの照明の映り込み（ItemStudio.hlsl）を足す。
// 虹色の膜の色（シャボン玉）を見る向きで縁に足す。強さは頂点ごと（UV0 の x。Blender の道具の Mat の metal）と _Iridescence の大きい方。_Dissolve で薄くする（ItemLit と同じ用途）。
Shader "Airerage/ItemGlass"
{
    Properties
    {
        _FresnelPower ("Fresnel power", Float) = 3
        _FresnelAlpha ("Edge opacity", Range(0, 1)) = 0.55
        _Specular ("Highlight strength", Float) = 2.5
        _Reflection ("Reflection strength", Range(0, 2)) = 0.6
        _Iridescence ("Iridescence", Range(0, 1)) = 0
        _Dissolve ("Dissolve (0..1)", Range(0, 1)) = 0
        _Flash ("Flash (0..1)", Range(0, 1)) = 0
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent" }

        Pass
        {
            Name "ForwardGlass"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Back

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "ItemStudio.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half _FresnelPower;
                half _FresnelAlpha;
                half _Specular;
                half _Reflection;
                half _Iridescence;
                half _Dissolve;
                half _Flash;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                half4 color : COLOR;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                half4 color : COLOR;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float fogFactor : TEXCOORD2;
                half iridescence : TEXCOORD3;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Varyings Vert(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);
                VertexPositionInputs position = GetVertexPositionInputs(input.positionOS.xyz);
                output.positionCS = position.positionCS;
                output.positionWS = position.positionWS;
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.color = half4(SRGBToLinear(input.color.rgb), input.color.a);
                output.fogFactor = ComputeFogFactor(position.positionCS.z);
                output.iridescence = max(_Iridescence, input.uv.x);
                return output;
            }

            half3 Iridescent(half t)
            {
                return 0.5 + 0.5 * cos(6.28318 * (t + half3(0.0, 0.33, 0.67)));
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                float3 n = NormalizeNormalPerPixel(input.normalWS);
                float3 v = GetWorldSpaceNormalizeViewDir(input.positionWS);
                half ndv = saturate(dot(n, v));
                half fresnel = pow(1.0 - ndv, _FresnelPower);
                Light light = GetMainLight();
                float3 h = normalize(light.direction + v);
                half spec = pow(saturate(dot(n, h)), 180.0) * _Specular;
                half3 reflected = ItemStudioEnv(reflect(-v, n), 0.04) * _Reflection;
                half3 color = input.color.rgb * (0.35 + 0.65 * max(SampleSH(n), half3(0.25, 0.26, 0.3))) + reflected * (0.25 + fresnel) + light.color * spec;
                color += Iridescent(ndv * 1.6 + 0.15) * input.iridescence * (0.25 + fresnel);
                color = lerp(color, half3(2, 2, 2), saturate(_Flash));
                half alpha = saturate(input.color.a + fresnel * _FresnelAlpha + spec * 0.5) * (1.0 - _Dissolve);
                color = MixFog(color, input.fogFactor);
                return half4(color, alpha);
            }
            ENDHLSL
        }
    }
}
