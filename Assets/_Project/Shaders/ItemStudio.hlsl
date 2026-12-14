// アイテムの 3D モデルの映り込み（ItemLit・ItemGlass で共有。docs/20 10 章）。
// ステージによって反射のプローブ（空の映り込み）がなく、金属が黒くつぶれるので、写真の撮影のスタジオの照明を式で作って映す:
// 上は明るい空、地平線は少し暗く、下は暗い床。左上の手前に大きな四角い照明（ソフトボックス）、右奥に細い照明（縁の光）。
// 粗い面ほど照明をぼかして弱くする（滑らかさ 1 で鋭い映り込み、0 でほぼ平らな明るさ）。
// 向き: ステージのカメラは +Z を見る（手前が −Z）。
#ifndef AIRERAGE_ITEM_STUDIO_INCLUDED
#define AIRERAGE_ITEM_STUDIO_INCLUDED

half3 ItemStudioEnv(half3 r, half perceptualRoughness)
{
    half rough = saturate(perceptualRoughness);
    half soft = 0.12 + rough * 0.9;
    half up = r.y;
    half3 sky = half3(0.92, 0.96, 1.05);
    half3 horizon = half3(0.42, 0.44, 0.5);
    half3 ground = half3(0.08, 0.075, 0.07);
    half3 upper = lerp(horizon, sky, smoothstep(0.0, 0.75 + soft * 0.4, up));
    half3 lower = lerp(horizon, ground, smoothstep(0.0, 0.35 + soft * 0.4, -up));
    half3 env = lerp(lower, upper, smoothstep(-soft * 0.25, soft * 0.25 + 0.02, up));
    // 照明: 鋭さは粗さで広げ、広げた分だけ弱める（光の量をおおよそ保つ）。
    half keyWidth = 0.05 + rough * 0.55;
    half key = smoothstep(1.0 - keyWidth, 1.0 - keyWidth * 0.25, dot(r, normalize(half3(-0.55, 0.62, -0.56))));
    half rimWidth = 0.04 + rough * 0.45;
    half rim = smoothstep(1.0 - rimWidth, 1.0 - rimWidth * 0.2, dot(r, normalize(half3(0.78, 0.3, 0.55))));
    half fill = smoothstep(1.0 - (0.1 + rough * 0.5), 1.0, dot(r, normalize(half3(0.6, -0.1, -0.79))));
    half fade = 1.0 - rough * 0.75;
    env += (key * 2.6 + rim * 1.4 + fill * 0.5) * fade;
    return env;
}

#endif
