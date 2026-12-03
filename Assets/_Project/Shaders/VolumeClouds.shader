// 体積の雲（ビル街の雲海。2026-12-03 の要望: 雲の輪郭がまだ気になる。世の中の 3D ゲームの雲の描き方を調べて、違和感のない雲に）。
// 網のかたまり（前の Airerage/CloudPuff）は、どう縁をぼかしても「物の輪郭」が残る。今の 3D ゲームの雲（Horizon Zero Dawn の Nubis、
// Unreal Engine の Volumetric Cloud、Frostbite の雲）は、形を網で持たず、空の層（箱）の中の「濃さの場」を視線に沿って少しずつ進みながら
// 足し合わせる（レイマーチ）。濃さは 3D の雑音（CloudNoise。パーリン・ウォーリー）から作るので、縁は自然に薄れていき、輪郭がない。
// - 濃さ: 雲の層の中の高さの形（底は平ら、上は丸い）× 広い範囲の雲の量（覆う割合。手前は切れ間が多く、奥はほぼ一面の雲海）で、形の
//   雑音を削る（Nubis の remap）。縁はさらに細かい雑音で削る（底はちぎれた煙、上はもこもこ）。雲はゆっくり流れる。
// - 光: 光の向きへ数歩進んで、その間の雲の濃さで光の届き方（ベールの法則）を決める。光は何度も散らばるので、弱めた散らばりを 3 回
//   足す（多重散乱の近似。Hillaire / Wrenninge）。前へ強く散らばる性質（Henyey-Greenstein の位相関数。太陽の側の縁が明るく光る）、
//   空からの光（上ほど明るい）、夜は下からの街の明かり。
// - 深度: 不透明な物（ビル・足場）の手前で進むのを止める（ビルが雲を突き抜けて立つ。雲はビルの手前にも奥にも自然に重なる）。
// - 層の天井: 足場のまわりは撃破の線より下（_NearTop）、奥へ行くほど高くなる（遠くの雲だけ大きく盛り上がり、地平線の雲の縁が平らな線に
//   ならない）。
// - 歩幅: カメラから遠いほど長くする（近くは細かく、遠くは粗く。地平線へ向かう長い視線でも歩みの数が足りる）。
// - 夜: 下の街の明かりが雲を透ける（下へ 2 歩進んで、その間の雲が薄いほど明るい。雲の切れ目の縁や薄い所がネオンの色に光る）。
// - 遠くは Unity の霧に溶ける（雲の見えている平均の距離で霧を掛ける）。カメラのすぐ近くは薄くする。
// 箱（_BoxMin〜_BoxMax）の網の裏の面を描き、箱の中を進む（カメラが箱の中にいても描ける）。
Shader "Airerage/VolumeClouds"
{
    Properties
    {
        _NoiseTex ("Cloud noise (3D, CloudNoise)", 3D) = "white" {}
        _BoxMin ("Cloud box min (world)", Vector) = (-1300, -58, -80, 0)
        _BoxMax ("Cloud box max (world)", Vector) = (1300, -8, 1000, 0)
        _NearTop ("Cloud top near the stage (world y)", Float) = -24
        _ShapeScale ("Shape noise scale (1/m)", Float) = 0.0042
        _ShapeStretch ("Shape vertical frequency", Float) = 2
        _DetailScale ("Detail noise scale (1/m)", Float) = 0.016
        _WeatherScale ("Coverage map scale (1/m)", Float) = 0.0007
        _CoverageNear ("Coverage near", Range(0, 1)) = 0.5
        _CoverageFar ("Coverage far", Range(0, 1)) = 0.78
        _CoverageNearZ ("Near coverage until z", Float) = 120
        _CoverageFarZ ("Far coverage from z", Float) = 450
        _PatchStrength ("Coverage patches", Range(0, 2)) = 0.8
        _CenterBoost ("Extra coverage around the stage", Range(0, 1)) = 0.15
        _Density ("Extinction per meter", Float) = 0.12
        _Erosion ("Detail erosion", Range(0, 1)) = 0.4
        _SunScale ("Light scale", Float) = 0.8
        _AmbientTop ("Sky light on tops", Color) = (0.72, 0.8, 0.95, 1)
        _AmbientBottom ("Sky light at the base", Color) = (0.38, 0.44, 0.56, 1)
        _GlowColor ("Light from below (night city)", Color) = (0, 0, 0, 1)
        _PhaseG ("Forward scattering", Range(0, 0.95)) = 0.6
        _PhaseBack ("Back scattering", Range(-0.9, 0)) = -0.25
        _Wind ("Wind (m/s)", Vector) = (2.5, 0, 0.8, 0)
        _Steps ("Max steps", Float) = 96
        _MinStep ("Step near the camera (m)", Float) = 1.2
        _StepGrowth ("Step growth per meter", Float) = 0.03
        _GlowReach ("Light from below: reach (m)", Float) = 14
        _EdgeFade ("Fade at the box sides (m)", Float) = 150
        _NearFade ("Fade near the camera (m)", Float) = 14
        _FogAmount ("Fog amount", Range(0, 1)) = 1
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent-20" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }

        Pass
        {
            Name "VolumeClouds"
            Tags { "LightMode" = "UniversalForward" }
            Blend One OneMinusSrcAlpha
            ZWrite Off
            ZTest Always
            Cull Front

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #pragma target 3.5

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            TEXTURE3D(_NoiseTex);
            SAMPLER(sampler_NoiseTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _BoxMin;
                float4 _BoxMax;
                float _NearTop;
                float _ShapeScale;
                float _ShapeStretch;
                float _DetailScale;
                float _WeatherScale;
                float _CoverageNear;
                float _CoverageFar;
                float _CoverageNearZ;
                float _CoverageFarZ;
                float _PatchStrength;
                float _CenterBoost;
                float _Density;
                float _Erosion;
                float _SunScale;
                half4 _AmbientTop;
                half4 _AmbientBottom;
                half4 _GlowColor;
                float _PhaseG;
                float _PhaseBack;
                float4 _Wind;
                float _Steps;
                float _MinStep;
                float _StepGrowth;
                float _GlowReach;
                float _EdgeFade;
                float _NearFade;
                float _FogAmount;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                return output;
            }

            // 視線（ro から rd）と箱の重なり（入る距離・出る距離）。
            float2 RayBox(float3 ro, float3 rd)
            {
                float3 inv = 1.0 / (abs(rd) > 1e-6 ? rd : (rd >= 0 ? 1e-6 : -1e-6));
                float3 t0 = (_BoxMin.xyz - ro) * inv;
                float3 t1 = (_BoxMax.xyz - ro) * inv;
                float3 lo = min(t0, t1);
                float3 hi = max(t0, t1);
                return float2(max(max(lo.x, lo.y), lo.z), min(min(hi.x, hi.y), hi.z));
            }

            float CloudRemap(float value, float low, float high)
            {
                return saturate((value - low) / (high - low));
            }

            // 雲の量（0〜1）と、その所の雲のてっぺんの高さ（層の中の割合）。広い範囲の雑音のむらで、雲のかたまりと切れ間を散らす。
            float2 CloudCoverage(float2 xz, float time)
            {
                float2 moved = (xz + _Wind.xz * time * 0.3) * _WeatherScale;
                float4 w = SAMPLE_TEXTURE3D_LOD(_NoiseTex, sampler_NoiseTex, float3(moved.x, 0.37, moved.y), 0);
                float patch = CloudRemap(w.r * 0.7 + w.g * 0.3, 0.5, 0.82);
                float far = CloudRemap(xz.y, _CoverageNearZ, _CoverageFarZ);
                float coverage = lerp(_CoverageNear, _CoverageFar, far) + (patch - 0.5) * _PatchStrength;
                // 足場のビルのまわり（根元を隠す）。
                float2 center = xz / float2(80.0, 45.0) - float2(0.0, 0.1);
                coverage += _CenterBoost * exp(-dot(center, center));
                coverage = saturate(coverage);
                float top = lerp(0.5, 1.0, saturate(coverage * 0.8 + patch * 0.3));
                return float2(coverage, top);
            }

            // その所の雲の層の天井（ワールドの y）。足場のまわり（奥行き _CoverageNearZ まで）は撃破の線より下の _NearTop、奥へ行くほど
            // 箱の上（_BoxMax.y）まで高くなる（遠くの雲だけ大きく盛り上がり、地平線の雲の縁が平らな線にならない）。
            float CloudCeiling(float z)
            {
                return lerp(_NearTop, _BoxMax.y, CloudRemap(z, _CoverageNearZ, _CoverageFarZ));
            }

            // 層の中の高さ hf（0 底〜1 上）での形（底はすぐ平らに立ち上がり、上はてっぺんへ向けて丸く細る）。
            float CloudHeightProfile(float hf, float top)
            {
                return CloudRemap(hf, 0.0, 0.14) * (1.0 - CloudRemap(hf, top * 0.45, top));
            }

            // 雲の濃さ（0〜1）。detail が偽なら縁を細かく削らない（光を調べる歩みで使う軽い版）。
            float CloudDensity(float3 p, float time, bool detail)
            {
                float hf = (p.y - _BoxMin.y) / (CloudCeiling(p.z) - _BoxMin.y);
                if (hf >= 1.0 || hf <= 0.0)
                {
                    return 0.0;
                }
                float2 coverage = CloudCoverage(p.xz, time);
                float profile = CloudHeightProfile(hf, coverage.y);
                if (profile <= 0.0 || coverage.x <= 0.0)
                {
                    return 0.0;
                }
                float3 drift = _Wind.xyz * time;
                float3 q = p + drift;
                float4 n = SAMPLE_TEXTURE3D_LOD(_NoiseTex, sampler_NoiseTex, float3(q.x, q.y * _ShapeStretch, q.z) * _ShapeScale, 0);
                float pw = CloudRemap(n.r, 0.58, 0.9);
                float fbm = CloudRemap(n.g * 0.625 + n.b * 0.25 + n.a * 0.125, 0.32, 0.72);
                float shape = saturate(pw * 0.7 + fbm * 0.3);
                // Nubis の削り方: 形 × 高さの形のうち、覆う割合で決まる高さより上だけを残す。
                float density = saturate((shape * profile - (1.0 - coverage.x)) / max(coverage.x, 0.05));
                // 箱の横の端で薄れる（箱の形を見せない）。
                float edge = min(min(p.x - _BoxMin.x, _BoxMax.x - p.x), min(p.z - _BoxMin.z, _BoxMax.z - p.z));
                density *= saturate(edge / max(_EdgeFade, 0.001));
                if (!detail || density <= 0.0)
                {
                    return density;
                }
                float4 d = SAMPLE_TEXTURE3D_LOD(_NoiseTex, sampler_NoiseTex, (q * 1.7 + float3(0.0, time * 0.6, 0.0)) * _DetailScale, 0);
                float dfbm = CloudRemap(d.g * 0.625 + d.b * 0.25 + d.a * 0.125, 0.32, 0.72);
                // 底の方はちぎれた煙（反転した雑音）、上はもこもこ（そのままの雑音）。
                float erosion = lerp(1.0 - dfbm, dfbm, saturate(hf * 2.5)) * _Erosion;
                return saturate((density - erosion) / max(1.0 - erosion, 0.05));
            }

            // Henyey-Greenstein の位相関数（4π を掛けて、どの向きにも同じに散らばるとき 1 になるように）。
            float CloudPhase(float cosTheta, float g)
            {
                float g2 = g * g;
                return (1.0 - g2) / pow(max(1.0 + g2 - 2.0 * g * cosTheta, 1e-4), 1.5);
            }

            float CloudDualPhase(float cosTheta, float scale)
            {
                return lerp(CloudPhase(cosTheta, _PhaseG * scale), CloudPhase(cosTheta, _PhaseBack * scale), 0.35);
            }

            // 画面の画素ごとのずらし（歩みの縞を目立たなくする。Interleaved Gradient Noise）。
            float CloudDither(float2 pixel)
            {
                return frac(52.9829189 * frac(dot(pixel, float2(0.06711056, 0.00583715))));
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float3 ro = _WorldSpaceCameraPos;
                float3 rd = normalize(input.positionWS - ro);
                float2 hit = RayBox(ro, rd);
                float tNear = max(hit.x, 0.0);
                float tFar = hit.y;
                // 不透明な物（ビル・足場・地面）の手前で止める。
                float2 uv = GetNormalizedScreenSpaceUV(input.positionCS);
                #if UNITY_REVERSED_Z
                float rawDepth = SampleSceneDepth(uv);
                #else
                float rawDepth = lerp(UNITY_NEAR_CLIP_VALUE, 1.0, SampleSceneDepth(uv));
                #endif
                float3 scenePosition = ComputeWorldSpacePosition(uv, rawDepth, UNITY_MATRIX_I_VP);
                float tScene = length(scenePosition - ro);
                tFar = min(tFar, tScene);
                clip(tFar - tNear - 0.01);

                float time = _Time.y;
                int steps = (int)clamp(_Steps, 16.0, 160.0);
                // 歩幅はカメラから遠いほど長く（近くは細かく、遠くは粗く。遠くは霧に溶けるので粗くても見えない）。
                float t = tNear + _MinStep * CloudDither(input.positionCS.xy);

                Light light = GetMainLight();
                float3 sunDir = normalize(light.direction);
                float3 sunColor = light.color * _SunScale;
                float cosTheta = dot(rd, sunDir);
                // 多重散乱の近似（散らばるたびに、明るさ 1/2・届き方 1/2・前への偏り 1/2）。
                float phase0 = CloudDualPhase(cosTheta, 1.0);
                float phase1 = CloudDualPhase(cosTheta, 0.5);
                float phase2 = CloudDualPhase(cosTheta, 0.25);
                bool glowing = dot(_GlowColor.rgb, 1.0) > 0.001;

                float transmittance = 1.0;
                float3 color = 0.0;
                float weightedT = 0.0;
                float weight = 0.0;
                [loop]
                for (int i = 0; i < steps && t < tFar; i++)
                {
                    float stepLength = min(max(_MinStep, t * _StepGrowth), tFar - t + 0.01);
                    float3 p = ro + rd * (t + stepLength * 0.5);
                    float density = CloudDensity(p, time, true);
                    // カメラのすぐ近くは薄く（雲の中に入っても大きなかたまりが視界をふさがない）。
                    density *= saturate((t - _NearFade * 0.3) / max(_NearFade, 0.001));
                    if (density > 0.003)
                    {
                        // 光の向きへ 4 歩（遠くほど長い歩み）進んで、光を遮る雲の濃さを足す。
                        float opticalDepth = 0.0;
                        float lightStep = 1.5;
                        float3 lp = p;
                        [unroll]
                        for (int j = 0; j < 4; j++)
                        {
                            lp += sunDir * lightStep;
                            opticalDepth += CloudDensity(lp, time, false) * lightStep;
                            lightStep *= 2.2;
                        }
                        float tau = opticalDepth * _Density;
                        float sun = exp(-tau) * phase0 + 0.5 * exp(-tau * 0.5) * phase1 + 0.25 * exp(-tau * 0.25) * phase2;
                        // 粉の効果（雲の奥の、光が入ったばかりの所は少し暗い。Nubis の Beer-Powder）。
                        float powder = 1.0 - exp(-density * _Density * 12.0);
                        float hf = saturate((p.y - _BoxMin.y) / (CloudCeiling(p.z) - _BoxMin.y));
                        // 空からの光（上ほど明るく、雲の谷や底は暗い）。
                        float3 ambient = lerp(_AmbientBottom.rgb, _AmbientTop.rgb, hf) * lerp(0.45, 1.0, hf * hf);
                        float3 glow = 0.0;
                        if (glowing)
                        {
                            // 夜の街の明かりは下から（下へ 2 歩進んで、その間の雲が厚いほど届かない。薄い所ほど透けて光る）。
                            float below = CloudDensity(p - float3(0.0, _GlowReach * 0.35, 0.0), time, false) * 0.35
                                + CloudDensity(p - float3(0.0, _GlowReach, 0.0), time, false) * 0.65;
                            glow = _GlowColor.rgb * exp(-below * _Density * _GlowReach) * lerp(1.0, 0.35, hf);
                        }
                        float3 scattered = sunColor * sun * lerp(0.4, 1.0, powder) + ambient + glow;
                        float extinction = density * _Density;
                        float stepTransmittance = exp(-extinction * stepLength);
                        float absorbed = transmittance * (1.0 - stepTransmittance);
                        color += scattered * absorbed;
                        weightedT += t * absorbed;
                        weight += absorbed;
                        transmittance *= stepTransmittance;
                        if (transmittance < 0.01)
                        {
                            break;
                        }
                    }
                    t += stepLength;
                }
                float alpha = 1.0 - transmittance;
                clip(alpha - 0.002);
                // 遠くは霧に溶ける（雲の見えている平均の距離で霧を掛ける）。
                float3 unpremultiplied = color / max(alpha, 1e-4);
                float3 seen = ro + rd * (weightedT / max(weight, 1e-5));
                float fogFactor = ComputeFogFactor(TransformWorldToHClip(seen).z);
                float3 fogged = MixFog(unpremultiplied, fogFactor);
                unpremultiplied = lerp(unpremultiplied, fogged, _FogAmount);
                return half4(unpremultiplied * alpha, alpha);
            }
            ENDHLSL
        }
    }
}
