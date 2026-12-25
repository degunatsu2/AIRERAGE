// 空気の塊が広がる衝撃波（FATAL。2026-11-24 の要望: F6 の歪む輪は透明にして、背景を歪ませる）。URP の全画面の処理
// （FullScreenPassRendererFeature。仕上げの画面処理の前）で、写した画面を少しずれた所から読んで、輪の所だけ景色を屈折させる。
// アニメ・ゲームの「空気の歪み」（熱のゆらぎや衝撃波）と同じく、輪そのものは描かず、輪の内側へ押し込み外側へ押し出すように景色を
// ずらす（中心からの距離のガウスの傾き）。輪が通る間は、中心の近くを赤と青に分ける（色収差。虹色のずれ）。
// 波は最大 4 つ（ScreenShockwaves が毎フレーム _ShockWaves・_ShockShape・_ShockWaveCount に入れる）。0 なら写した画面をそのまま返す。
// 2026-11-25 の要望（空気の波が見えにくい。もっと目に見える形で大きく揺らす・色収差を強く）で、押す強さと輪の幅を大きくし、主の輪の
// 内側に追いかける小さな波を 2 つ（アニメの衝撃波の何重もの輪・水面の波紋の減衰する列）、輪の前の縁を少し明るく・すぐ後ろを少し暗く
// （ガラスの縁のハイライトと影。一様な空の上でも塊の縁が見える）、色収差を輪の縁にも、当たった瞬間の画面の小さな揺れ（_ShockJitter）を足した。
// 2026-12-25（docs/15 6.80）: 当たった瞬間の数コマだけの、2 色の平らな絵（_ShockImpact.x が 1 か 2 の間）。写した画面の明るさの変わり目を輪郭線に、
// 暗い所を影にして、当たった所から外へ広がる集中線を足す（手描きのアニメの「インパクトフレーム」）。
Shader "Airerage/Shockwave"
{
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" }
        ZWrite Off
        ZTest Always
        Cull Off
        Blend Off

        Pass
        {
            Name "Shockwave"

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"

            #define MAX_WAVES 4
            // xy: 中心（画面の UV）、z: 輪の半径（画面の高さを 1 とした長さ）、w: 押す強さ（画面の高さを 1 とした長さ）。
            float4 _ShockWaves[MAX_WAVES];
            // x: 輪の幅（画面の高さを 1 とした長さ）、y: 色収差の強さ（画面の高さを 1 とした長さ）、z: 縁の明暗の強さ（明るさの割合）。
            float4 _ShockShape[MAX_WAVES];
            float _ShockWaveCount;
            // 画面全体の揺れ（画面の高さを 1 とした長さ）。
            float2 _ShockJitter;
            // x: 0 なし・1（濃い紺の地に白い線）・2（色の地に濃い影）、yz: 中心（画面の UV）、w: 集中線の乱れ。
            float4 _ShockImpact;
            half4 _ShockImpactColor;

            float Hash(float n)
            {
                return frac(sin(n * 12.9898 + _ShockImpact.w * 7.13) * 43758.5453);
            }

            // 見た目の明るさ（0〜1）。
            float Luma(float2 uv)
            {
                half3 c = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, uv).rgb;
                return sqrt(saturate(dot(c, half3(0.299, 0.587, 0.114))));
            }

            half3 ImpactPicture(float2 uv, float aspect)
            {
                // 輪郭: 画面の高さ 1080 で 1.5 点ずつ離れた所との、明るさの差。
                float2 e = float2(0.0014 / aspect, 0.0014);
                float l = Luma(uv);
                float dx = Luma(uv + float2(e.x, 0)) - Luma(uv - float2(e.x, 0));
                float dy = Luma(uv + float2(0, e.y)) - Luma(uv - float2(0, e.y));
                float edge = smoothstep(0.07, 0.16, abs(dx) + abs(dy));
                float dark = 1.0 - smoothstep(0.34, 0.40, l);

                // 集中線: 角度を分けた 1 本ずつに、始まる距離と太さの乱れ。外へ行くほど太い。
                float2 d = uv - _ShockImpact.yz;
                d.x *= aspect;
                float dist = length(d);
                float turn = (atan2(d.y, d.x) / 6.28318 + 0.5) * 46.0;
                float cell = floor(turn);
                float start = 0.15 + 0.34 * Hash(cell + 3.0);
                float wide = (0.10 + 0.34 * Hash(cell + 91.0)) * saturate((dist - start) * 2.2);
                float ray = step(abs(frac(turn) - 0.5), wide);

                half3 ink = half3(0.0035, 0.0045, 0.011);
                half3 paper = half3(0.92, 0.94, 0.97);
                if (_ShockImpact.x < 1.5)
                {
                    return lerp(ink, paper, saturate(edge + ray));
                }
                return lerp(_ShockImpactColor.rgb, ink, saturate(max(dark, edge) + ray));
            }

            // 輪の前の側は外へ、後ろの側は内へ押す形（ガウスの傾き。x は輪からの距離を幅で割った値。最大 1）。
            float PushProfile(float x)
            {
                return -x * exp(-x * x) * 1.6487;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float2 uv = input.texcoord;
                float aspect = _ScreenParams.x / max(_ScreenParams.y, 1.0);
                if (_ShockImpact.x > 0.5)
                {
                    return half4(ImpactPicture(uv, aspect), SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, uv).a);
                }
                float2 offset = 0;
                float2 split = 0;
                float shade = 0;
                int count = (int)_ShockWaveCount;
                for (int i = 0; i < MAX_WAVES; i++)
                {
                    if (i >= count)
                    {
                        break;
                    }
                    float4 wave = _ShockWaves[i];
                    float4 shape = _ShockShape[i];
                    float2 d = uv - wave.xy;
                    d.x *= aspect;
                    float dist = length(d);
                    float2 dir = dist > 1e-4 ? d / dist : float2(0, 0);
                    float x = (dist - wave.z) / max(shape.x, 1e-3);
                    // 主の輪と、内側を追いかける小さな波 2 つ（中心の近くでは消す）。輪から離れると 0。
                    float nearCenter = saturate(dist / max(shape.x * 0.6, 1e-3));
                    float push = PushProfile(x) + (0.55 * PushProfile(x + 1.8) + 0.25 * PushProfile(x + 3.6)) * nearCenter;
                    offset += dir * push * wave.w;
                    // 縁の明暗: 前の縁を明るく、すぐ後ろを暗く（屈折した光の集まりと影）。
                    float rim = exp(-(x - 0.35) * (x - 0.35) * 6.0);
                    float trough = exp(-(x + 0.6) * (x + 0.6) * 5.0);
                    shade += (rim - 0.6 * trough) * shape.z;
                    // 色収差: 輪の内側と、輪の縁で強く、輪の外では消える。
                    float inside = saturate(1.0 - dist / max(wave.z + shape.x, 1e-3));
                    float band = exp(-x * x * 1.5);
                    split += dir * shape.y * (0.6 * inside + band);
                }
                offset.x /= aspect;
                split.x /= aspect;
                float2 base = uv - offset - float2(_ShockJitter.x / aspect, _ShockJitter.y);
                half4 source = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, base);
                half3 color = source.rgb;
                if (dot(split, split) > 1e-9)
                {
                    color.r = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, base - split).r;
                    color.b = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, base + split).b;
                }
                // 明るい縁は少し白を足す（暗い背景の上でも見える）。
                color = color * (1.0 + shade) + max(shade, 0.0) * 0.12;
                // 不透明度はそのまま渡す（透明な背景に写すカメラの絵: キャラクター選択の 3D モデルと顔の絵）。
                return half4(color, source.a);
            }
            ENDHLSL
        }
    }

    FallBack Off
}
