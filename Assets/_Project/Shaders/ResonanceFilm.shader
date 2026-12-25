// ガードの光の膜（docs/28 4 章）。体を包む楕円体に貼る。縁ほど濃く（フレネル）、真ん中は薄いので中の人が見える。
// - 六角形の升目: カメラの側から見た球の面に貼る（縁で細かくなる）。升目ごとに、出るとき・消えるときの順が違う。
// - 膜の表面を、斜めの淡い光の帯がゆっくり流れる。
// - 攻撃を受けると、受けた所（_Hit の向き）から光の輪が広がる（_Hit.w = 0 → 1）。
Shader "Airerage/ResonanceFilm"
{
    Properties
    {
        _Color ("Color", Color) = (0.08, 0.85, 0.78, 1)
        _Open ("Open (0 to 1 closes, up to 1.6 the new cells settle)", Range(0, 1.6)) = 1.6
        _Front ("Front (direction it opens from)", Vector) = (1, 0, 0, 0)
        _Hit ("Hit: direction, age (1 = none)", Vector) = (1, 0, 0, 1)
        _Cells ("Cells per radius", Float) = 4.6
        _Flash ("Flash", Range(0, 1)) = 0
        _Glow ("Glow", Float) = 1.5
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent+16" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Blend One OneMinusSrcAlpha
        ZWrite Off
        Cull Back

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
                float4 _Front;
                float4 _Hit;
                float _Open;
                float _Cells;
                float _Flash;
                float _Glow;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 onBall : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float3 viewWS : TEXCOORD2;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                float3 world = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(world);
                output.onBall = input.positionOS.xyz;
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.viewWS = GetWorldSpaceViewDir(world);
                return output;
            }

            float Hash(float2 p)
            {
                return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453);
            }

            // 六角形の升目: xy = 升目の番号、z = 縁までの距離（0 が縁、0.5 が真ん中）。
            float3 Hexagon(float2 p)
            {
                const float2 step2 = float2(1.0, 1.7320508);
                float2 a = p - step2 * floor(p / step2 + 0.5);
                float2 b = p - step2 * (floor(p / step2) + 0.5);
                float2 g = dot(a, a) < dot(b, b) ? a : b;
                float2 q = abs(g);
                float edge = 0.5 - max(dot(q, float2(0.5, 0.8660254)), q.x);
                return float3(p - g, edge);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float3 n = normalize(input.normalWS);
                float facing = saturate(dot(n, normalize(input.viewWS)));
                float rim = pow(1.0 - facing, 2.4);

                // 球の面に貼った升目（手前の真ん中から測った角度で広げる）。
                float3 ball = normalize(input.onBall);
                float flat = length(ball.xy);
                float2 p = ball.xy * (flat > 1e-4 ? asin(saturate(flat)) / flat : 1.0) * _Cells;
                float3 hexagon = Hexagon(p);
                float key = Hash(hexagon.xy);
                float pixel = max(fwidth(hexagon.z), 1e-4);
                float grid = saturate((0.045 - hexagon.z) / pixel + 0.5);

                // 開き方: _Front の側の升目から先に出る。
                float order = 0.62 * (0.5 - 0.5 * dot(ball, normalize(_Front.xyz))) + 0.38 * key;
                float cell = smoothstep(order, order + 0.18, _Open * 1.2);
                float fresh = cell * (1.0 - smoothstep(order + 0.18, order + 0.5, _Open * 1.2));

                // 流れる光の帯と、攻撃を受けた所から広がる輪。
                float sheen = smoothstep(0.72, 1.0, sin((ball.x * 0.8 + ball.y) * 5.0 - _Time.y * 2.6));
                float angle = acos(clamp(dot(ball, normalize(_Hit.xyz)), -1.0, 1.0));
                float wave = _Hit.w * 2.8;
                float ring = saturate(1.0 - abs(angle - wave) / 0.32) * (1.0 - _Hit.w);
                float struck = saturate(1.0 - angle / 0.9) * (1.0 - _Hit.w) * (1.0 - _Hit.w);

                float alpha = 0.07 + 0.72 * rim + 0.09 * sheen + grid * (0.10 + 0.35 * rim + 0.75 * ring + 0.5 * struck + 0.5 * fresh)
                    + 0.30 * ring + 0.45 * struck + 0.30 * fresh + 0.35 * _Flash;
                float light = 0.55 * smoothstep(0.45, 1.0, rim) + 0.8 * ring * grid + 0.7 * struck + 0.6 * fresh + 0.7 * _Flash;
                alpha = saturate(alpha) * cell;
                half3 colour = lerp(_Color.rgb, half3(1, 1, 1), saturate(light)) * lerp(1.0, _Glow, saturate(rim + light));
                return half4(colour * alpha, alpha * 0.85);
            }
            ENDHLSL
        }
    }

    FallBack Off
}
