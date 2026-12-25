// 光の翼（docs/28 3.3。STORM RUNNER の R）。1 枚ずつの羽根・前の縁の骨・手首の結晶・付け根の輪を、1 つのメッシュで描く。
// - POSITION は開いた形、TEXCOORD1 はたたんだ形。_Open で、付け根の羽根から順に開く。
// - color.r = 種類（0 羽根、0.5 光の線、1 結晶）、g = 開く順（0 先に開く → 1 後）、b = 層の濃さ、a = 端のぼかし。
// - 羽根は、付け根ほど白く濃く、先へ行くほど色だけになって透ける。真ん中の軸と縁だけが細く光る。
Shader "Airerage/WingOfLight"
{
    Properties
    {
        [NoScaleOffset] _Noise ("Noise (R brush, G flow, B lines, A torn)", 2D) = "gray" {}
        _Light ("Light", Color) = (0.95, 1, 0.98, 1)
        _Mid ("Mid", Color) = (0.1, 0.85, 0.78, 1)
        _Deep ("Deep", Color) = (0.05, 0.35, 0.75, 1)
        _Open ("Open", Range(0, 1)) = 1
        _Bend ("Bend: amount (rad), tip lag (rad)", Vector) = (0, 0, 0, 0)
        _Fade ("Fade: dissolve 0-1, opacity, spark 0-1", Vector) = (0, 1, 0, 0)
        _Glow ("Glow", Float) = 1.7
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent+8" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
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

            TEXTURE2D(_Noise);
            SAMPLER(sampler_Noise);

            CBUFFER_START(UnityPerMaterial)
                half4 _Light;
                half4 _Mid;
                half4 _Deep;
                float4 _Bend;
                float4 _Fade;
                float _Open;
                float _Glow;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                half4 color : COLOR;
                float2 uv : TEXCOORD0;
                float3 folded : TEXCOORD1;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                half4 color : COLOR;
                float3 uv : TEXCOORD0;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                float turn = saturate(_Open * 1.7 - input.color.g * 0.7);
                turn = turn * turn * (3.0 - 2.0 * turn);
                float3 p = lerp(input.folded, input.positionOS.xyz, turn);
                // 羽ばたきのしなり: 付け根から離れるほど大きく、遅れて曲がる。
                float reach = length(p.xy);
                float angle = _Bend.x * reach + _Bend.y * reach * reach;
                float s, c;
                sincos(angle, s, c);
                p.xy = float2(c * p.x - s * p.y, s * p.x + c * p.y);
                output.positionCS = TransformObjectToHClip(p);
                output.color = input.color;
                output.uv = float3(input.uv, turn);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float u = input.uv.x;
                float v = input.uv.y;
                float kind = input.color.r;
                float order = input.color.g;
                float torn = SAMPLE_TEXTURE2D(_Noise, sampler_Noise, float2(u * 0.5 + order * 1.7, v * 0.3 + order)).a;
                float keep = smoothstep(_Fade.x * 1.5 - 0.5, _Fade.x * 1.5, torn * 0.75 + 0.25 * (1.0 - u));

                if (kind > 0.25)
                {
                    // 光の線と結晶: 芯は白く、外は主な色。結晶の面の明るさは uv.x に入っている。
                    float off = abs(v - 0.5) * 2.0;
                    float core = kind > 0.75 ? 0.35 + 0.65 * u : smoothstep(0.75, 0.15, off);
                    float body = kind > 0.75 ? 0.92 : smoothstep(1.0, 0.35, off);
                    float shown = body * input.color.a * input.color.b * keep * _Fade.y * smoothstep(0.0, 0.25, input.uv.z);
                    half3 bright = lerp(_Mid.rgb * 1.1, _Light.rgb * _Glow, core);
                    return half4(bright * shown, shown * 0.85);
                }

                float off = abs(v - 0.5) * 2.0;
                float pixel = max(fwidth(off), 1e-3);
                // 羽枝: 軸から縁へ、先の方へ斜めに流れる細かい筋と、先へ抜けていく風。
                half flow = SAMPLE_TEXTURE2D(_Noise, sampler_Noise, float2(u * 0.8 - _Time.y * 0.55 + order * 2.1, v * 0.35 + order * 1.3)).r;
                float comb = (u * 2.6 - off * 0.55) * 26.0;
                float combPixel = fwidth(comb);
                float barbs = lerp(0.5 + 0.5 * sin(comb * 6.2832), 0.5, saturate(combPixel * 2.2 - 0.3));
                // 縁の細い光と、真ん中の軸（遠くでも消えないように、画面の 1 ピクセルより細くしない）。
                float rim = smoothstep(1.0 - max(0.12, pixel * 2.0), 1.0 - pixel * 0.8, off) * smoothstep(1.0, 1.0 - pixel, off) * step(0.5, v);
                float quill = smoothstep(max(0.09, pixel * 1.2), 0.0, off) * smoothstep(1.0, 0.55, u);
                float edge = smoothstep(1.0, 1.0 - max(0.08, pixel * 1.5), off);

                float root = smoothstep(0.62, 0.0, u);
                float face = lerp(0.26, 0.44, root) * (0.72 + 0.28 * barbs) + 0.24 * flow * smoothstep(1.0, 0.35, u);
                float light = saturate(root * 0.42 + 0.6 * quill + 0.3 * flow * flow);
                half3 colour = lerp(lerp(_Mid.rgb * 1.12, _Deep.rgb, smoothstep(0.3, 1.0, u) * 0.8), _Light.rgb * _Glow, light);
                float thick = saturate(face * edge + 0.55 * quill);
                // 前の縁の側だけに光の線（両側に引くと、針金の輪郭に見える）。先へ行くほど細く残る。
                float line01 = rim * lerp(0.8, 0.45, u);
                colour = lerp(colour, _Light.rgb * _Glow * 0.92, saturate(line01));
                thick = saturate(max(thick, line01));
                // 後ろの縁の側は、濃い色の細いふち。雪や白い壁の前でも、羽根の 1 枚ずつが分かる。
                float shade = smoothstep(1.0 - max(0.34, pixel * 2.5), 1.0 - pixel, off) * smoothstep(1.0, 1.0 - pixel, off) * step(v, 0.5) * lerp(0.62, 0.4, u);
                colour = lerp(colour, _Deep.rgb * 0.82, shade);
                thick = saturate(max(thick, shade));
                // 開くとき、光が付け根から先へ走る。
                float run = input.uv.z * 1.5;
                float wipe = 1.0 - smoothstep(run - 0.12, run, u);
                float front = smoothstep(run - 0.32, run - 0.06, u) * wipe * step(input.uv.z, 0.995);
                colour = lerp(colour, _Light.rgb * _Glow * 1.2, front);
                float alpha = saturate(thick + 0.5 * front * edge) * wipe * input.color.a * input.color.b * keep * _Fade.y;
                return half4(colour * alpha, alpha * 0.9);
            }
            ENDHLSL
        }
    }

    FallBack Off
}
