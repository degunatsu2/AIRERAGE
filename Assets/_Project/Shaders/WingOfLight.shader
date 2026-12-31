// 光の翼（docs/28 3.4。STORM RUNNER の R）。硬い骨組みと、そこから離れて浮く「光の粒でできた羽」を描く。
// - POSITION は開いた形、TEXCOORD1 はたたんだ形（散る羽根では、縮んだ形）。_Open で、決まった順に動く。
// - color.r = 種類: 0 骨組みの硬い面、0.25 縁の外のにじみ、0.5 羽の中（光の粒）、0.75 流れる粒、1 縁の線。g = 開く順、b = 濃さ、a = 羽の付け根 0 → 先 1。
// - 羽の中は、付け根では光の面、先へ行くほど、ひし形の粒にほどける。粒は付け根から先へ流れ続ける（_Flow は試合の時刻から作る。一時停止・巻き戻しに合う）。
//   遠くから見て粒が画面の点より細かくなったら、粒の濃さの平均に置き換える（ちらつかない）。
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
        _Flow ("Flow (seconds)", Float) = 0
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
                float _Flow;
            CBUFFER_END

            // 粒 1 つの升目の大きさ（メッシュの長さ）と、流れる速さ（1 秒に何升）。
            #define CELL 0.060
            #define SPEED 2.4

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                half4 color : COLOR;
                float2 uv : TEXCOORD0;
                float3 folded : TEXCOORD1;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float4 color : COLOR;
                float4 uv : TEXCOORD0; // xy = uv、z = 開き具合、w = 流れる粒の濃さ
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                float order = input.color.g;
                float turn = saturate(_Open * 1.8 - order * 0.8);
                float eased = 1.0 - (1.0 - turn) * (1.0 - turn) * (1.0 - turn);
                // 決まった所で、少し行きすぎてから止まる。
                eased += 0.10 * sin(eased * 3.14159) * turn;
                float3 p = lerp(input.folded, input.positionOS.xyz, eased);
                float shown = 1.0;
                if (input.color.r > 0.6 && input.color.r < 0.9)
                {
                    // 流れる粒: 真ん中（folded）から大きくなり、羽の先の方へ流れて、縮んで消える。
                    float life = frac(_Flow * input.uv.y + input.uv.x);
                    shown = saturate(life * 6.0) * (1.0 - life * life) * eased;
                    p = lerp(input.folded, input.positionOS.xyz, shown) + input.normalOS * life;
                }
                // 羽ばたきに合わせて、外の形ほど遠くへ離れる（1 つずつ浮いている）。
                p.xy *= 1.0 + _Bend.z * order;
                float reach = length(p.xy);
                float angle = _Bend.x * reach + _Bend.y * reach * reach;
                float s, c;
                sincos(angle, s, c);
                p.xy = float2(c * p.x - s * p.y, s * p.x + c * p.y);
                output.positionCS = TransformObjectToHClip(p);
                output.color = input.color;
                output.uv = float4(input.uv, turn, shown);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float kind = input.color.r;
                float along = input.color.a;
                // 消えるときは、先から順に。
                float keep = saturate((1.0 - _Fade.x) * (2.2 - along) - _Fade.x * along * 0.6);
                keep = _Fade.x <= 0.0 ? 1.0 : saturate(keep);
                float white = saturate(_Fade.z + 0.7 * step(input.uv.z, 0.98) * input.uv.z);
                half3 lit = _Light.rgb * _Glow;
                // 縁の色: 主な色（イメージカラー）。白く飛ばさず、色みを残す。外のにじみは、もう少し明るく（ブルームで光が広がる）。
                half3 rim = _Mid.rgb * 1.25;
                half3 colour;
                float alpha;
                float cover = 1.0;
                if (kind < 0.125)
                {
                    float tone = input.uv.x;
                    colour = tone < 0.5 ? lerp(_Deep.rgb * 0.95, _Mid.rgb, tone * 2.0) : lerp(_Mid.rgb, _Light.rgb * 1.06, tone * 2.0 - 1.0);
                    alpha = 0.98;
                }
                else if (kind < 0.375)
                {
                    // 縁の外のにじみ（加算）。
                    float off = 1.0 - input.uv.y;
                    alpha = off * off * 0.62;
                    colour = _Mid.rgb * 1.7;
                    cover = 0.0;
                }
                else if (kind < 0.625)
                {
                    float2 cell = input.uv.xy / CELL;
                    cell.x -= _Flow * SPEED;
                    float2 g = float2(cell.x + cell.y, cell.x - cell.y);
                    float2 id = floor(g);
                    float2 q = abs(frac(g) - 0.5);
                    // 粒ごとに、明るさが少し違い、またたく。
                    float seed = frac(sin(dot(id, float2(12.9898, 78.233))) * 43758.5453);
                    float blink = 0.78 + 0.22 * sin(_Flow * (5.0 + 5.0 * seed) + seed * 40.0);
                    float radius = lerp(0.56, 0.15, along) * lerp(0.85, 1.1, seed) * (1.0 - _Fade.x);
                    float wide = max(fwidth(g.x), 1e-4);
                    float speck = 1.0 - smoothstep(radius - wide * 0.7, radius + wide * 0.7 + 0.03, max(q.x, q.y));
                    float mean = saturate(4.0 * radius * radius);
                    float photon = lerp(speck * blink, mean, saturate(wide * 1.5 - 0.35));
                    // 付け根は光の面、先は粒だけ。
                    float body = lerp(0.62, 0.20, saturate(along * 1.25)) * (1.0 - _Fade.x);
                    alpha = saturate(body + photon * 0.75);
                    colour = lerp(_Mid.rgb * 1.15, lit, saturate(photon * (1.15 - 0.55 * along) + 0.25 * (1.0 - along)));
                    cover = 0.55;
                }
                else if (kind < 0.875)
                {
                    alpha = saturate(input.uv.w * 1.6);
                    colour = lerp(_Mid.rgb * 1.6, lit, 0.35);
                    cover = 0.4;
                }
                else
                {
                    float off = abs(input.uv.y - 0.5) * 2.0;
                    alpha = smoothstep(1.0, 0.45, off);
                    colour = rim;
                    cover = 0.92;
                }
                colour = lerp(colour, lit, white * 0.75);
                alpha = saturate(alpha) * input.color.b * keep * _Fade.y * smoothstep(0.0, 0.18, input.uv.z);
                return half4(colour * alpha, alpha * cover);
            }
            ENDHLSL
        }
    }

    FallBack Off
}
