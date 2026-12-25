// 光の翼（docs/28 3.4。STORM RUNNER の R）。平らな面と線だけで組んだ、幾何学の翼と羽根を描く。
// - POSITION は開いた形、TEXCOORD1 はたたんだ形（羽根では、かけらが散った形）。_Open で、付け根の形から順に動く。
// - color.r = 種類（0 面、1 線）、g = 開く順（0 先 → 1 後）、b = 濃さ。
// - uv.x = 面の明るさ（0 濃い色 → 0.5 主な色 → 1 白）、線は 1 が白・0 が主な色。uv.y = 線を横切る向き。
// 面ごとに明るさを 1 つに決めて（なめらかにぼかさない）、折り紙や結晶のように、面の切り替わりで形を見せる。
Shader "Airerage/WingOfLight"
{
    Properties
    {
        _Light ("Light", Color) = (0.95, 1, 0.98, 1)
        _Mid ("Mid", Color) = (0.1, 0.85, 0.78, 1)
        _Deep ("Deep", Color) = (0.05, 0.35, 0.75, 1)
        _Open ("Open", Range(0, 1)) = 1
        _Bend ("Bend: amount (rad), tip lag (rad), spread", Vector) = (0, 0, 0, 0)
        _Fade ("Fade: dissolve 0-1, opacity, flash 0-1, shine position", Vector) = (0, 1, 0, -10)
        _Glow ("Glow", Float) = 1.5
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
                float4 uv : TEXCOORD0; // xy = uv、z = 開き具合、w = 光の筋が通る向きの位置
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                float order = input.color.g;
                float turn = saturate(_Open * 1.8 - order * 0.8);
                float eased = 1.0 - (1.0 - turn) * (1.0 - turn) * (1.0 - turn);
                // 決まった所で、少し行きすぎてから止まる（機械がかみ合う動き）。
                eased += 0.10 * sin(eased * 3.14159) * turn;
                float3 p = lerp(input.folded, input.positionOS.xyz, eased);
                // 羽ばたきに合わせて、外の形ほど遠くへ離れる（1 つずつ浮いている）。
                p.xy *= 1.0 + _Bend.z * order;
                float reach = length(p.xy);
                float angle = _Bend.x * reach + _Bend.y * reach * reach;
                float s, c;
                sincos(angle, s, c);
                p.xy = float2(c * p.x - s * p.y, s * p.x + c * p.y);
                output.positionCS = TransformObjectToHClip(p);
                output.color = input.color;
                output.uv = float4(input.uv, turn, input.positionOS.x + input.positionOS.y * 0.6);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float order = input.color.g;
                // 先の形から順に消える。
                float keep = saturate((1.0 - _Fade.x * 1.35 + 0.35 * (1.0 - order)) * 3.0 - _Fade.x * 1.6);
                keep = _Fade.x <= 0.0 ? 1.0 : keep;
                float tone = input.uv.x;
                float shine = smoothstep(0.10, 0.02, abs(input.uv.w - _Fade.w));
                float white = saturate(_Fade.z + shine * 0.8 + 0.7 * step(input.uv.z, 0.98) * input.uv.z);
                half3 lit = _Light.rgb * _Glow;
                half3 colour;
                float alpha;
                if (input.color.r > 0.5)
                {
                    float off = abs(input.uv.y - 0.5) * 2.0;
                    alpha = smoothstep(1.0, 0.45, off);
                    colour = lerp(_Mid.rgb * 1.15, lit, tone);
                }
                else
                {
                    // 暗い面は濃い色、真ん中は主な色、明るい面は白に寄せた色。明るい面ほど濃く、暗い面は後ろが透ける。
                    colour = tone < 0.5 ? lerp(_Deep.rgb * 0.95, _Mid.rgb, tone * 2.0) : lerp(_Mid.rgb, lerp(_Mid.rgb, _Light.rgb, 0.85) * 1.10, tone * 2.0 - 1.0);
                    alpha = lerp(0.60, 0.90, tone);
                }
                colour = lerp(colour, lit, white * 0.75);
                alpha = saturate(alpha + white * 0.25) * input.color.b * keep * _Fade.y * smoothstep(0.0, 0.18, input.uv.z);
                return half4(colour * alpha, alpha * 0.92);
            }
            ENDHLSL
        }
    }

    FallBack Off
}
