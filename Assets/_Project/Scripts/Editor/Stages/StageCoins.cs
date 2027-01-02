using UnityEngine;

namespace Airerage.Editor
{
    /// <summary>
    /// 各ステージのコインの置き場所。tools/coins の道具が、導線の台本（tools/coins/routes）を本物のシミュレーションで動かした軌道から作る
    /// （docs/16 6.32）。手で書き換えない: 台本を直して bash tools/coins/build.sh で作り直す。
    /// </summary>
    internal static class StageCoins
    {
        public static readonly (Vector2, int)[] Alley =
        {
            // 街灯から看板へ
            (new Vector2(-11.4f, 11.2f), 1), (new Vector2(-10.1f, 13.3f), 1), (new Vector2(-8.4f, 14.4f), 1), (new Vector2(-7.5f, 16.1f), 1),
            // 街灯から看板へ（反対側）
            (new Vector2(11.4f, 11.2f), 1), (new Vector2(10.1f, 13.3f), 1), (new Vector2(8.4f, 14.4f), 1), (new Vector2(7.5f, 16.1f), 1),
            // 看板から広告塔へ
            (new Vector2(-9.2f, 18f), 1), (new Vector2(-8.8f, 20.7f), 1), (new Vector2(-7.8f, 23.2f), 1), (new Vector2(-6.4f, 25.5f), 1), (new Vector2(-4.8f, 27.6f), 1),
            // 看板から広告塔へ（反対側）
            (new Vector2(9.2f, 18f), 1), (new Vector2(8.8f, 20.7f), 1), (new Vector2(7.8f, 23.2f), 1), (new Vector2(6.4f, 25.5f), 1), (new Vector2(4.8f, 27.6f), 1),
            // 広告塔から空の振り子
            (new Vector2(-7.5f, 28.4f), 1), (new Vector2(-10.2f, 28.9f), 3), (new Vector2(-12.5f, 27.5f), 1), (new Vector2(-14.2f, 25.3f), 1), (new Vector2(-15.5f, 22.9f), 1),
            (new Vector2(-16.7f, 20.4f), 1), (new Vector2(-17.8f, 18f), 1), (new Vector2(-19.7f, 16f), 1), (new Vector2(-22.2f, 14.8f), 1), (new Vector2(-24.9f, 14.7f), 1),
            (new Vector2(-27.5f, 15.5f), 1), (new Vector2(-29.6f, 17.3f), 1), (new Vector2(-31f, 19.6f), 1), (new Vector2(-31.4f, 22.3f), 1), (new Vector2(-30.7f, 25f), 1),
            (new Vector2(-29f, 27f), 20),
            // 広告塔から空の振り子（反対側）
            (new Vector2(7.5f, 28.4f), 1), (new Vector2(10.2f, 28.9f), 3), (new Vector2(12.5f, 27.5f), 1), (new Vector2(14.2f, 25.3f), 1), (new Vector2(15.5f, 22.9f), 1),
            (new Vector2(16.7f, 20.4f), 1), (new Vector2(17.8f, 18f), 1), (new Vector2(19.7f, 16f), 1), (new Vector2(22.2f, 14.8f), 1), (new Vector2(24.9f, 14.7f), 1),
            (new Vector2(27.5f, 15.5f), 1), (new Vector2(29.6f, 17.3f), 1), (new Vector2(31f, 19.6f), 1), (new Vector2(31.4f, 22.3f), 1), (new Vector2(30.7f, 25f), 1),
            (new Vector2(29f, 27f), 20),
            // 外の端へ
            (new Vector2(-51.5f, 1f), 1), (new Vector2(-54f, 1f), 20),
            // 外の端へ（反対側）
            (new Vector2(51.5f, 1f), 1), (new Vector2(54f, 1f), 20),
            // 下水道の通路
            (new Vector2(-53.5f, -9.1f), 1), (new Vector2(-50.8f, -9.1f), 3), (new Vector2(-48.1f, -9.1f), 1), (new Vector2(-45.5f, -9.1f), 20), (new Vector2(-42.8f, -9.1f), 1),
            (new Vector2(-37.4f, -9.1f), 1), (new Vector2(-34.7f, -9.1f), 3), (new Vector2(-32.1f, -9.1f), 1), (new Vector2(-29.4f, -9.1f), 3), (new Vector2(-26.7f, -9.1f), 1),
            (new Vector2(-24f, -9.1f), 3), (new Vector2(-21.3f, -9.1f), 20), (new Vector2(-18.7f, -9.1f), 1), (new Vector2(-16f, -9.1f), 1),
            // 下水道の通路（反対側）
            (new Vector2(53.5f, -9.1f), 1), (new Vector2(50.8f, -9.1f), 3), (new Vector2(48.1f, -9.1f), 1), (new Vector2(45.5f, -9.1f), 20), (new Vector2(42.8f, -9.1f), 1),
            (new Vector2(37.4f, -9.1f), 1), (new Vector2(34.7f, -9.1f), 3), (new Vector2(32.1f, -9.1f), 1), (new Vector2(29.4f, -9.1f), 3), (new Vector2(26.7f, -9.1f), 1),
            (new Vector2(24f, -9.1f), 3), (new Vector2(21.3f, -9.1f), 20), (new Vector2(18.7f, -9.1f), 1), (new Vector2(16f, -9.1f), 1),
            // 水路の上
            (new Vector2(-14.2f, -9.1f), 3), (new Vector2(-12.3f, -7.2f), 1), (new Vector2(-9.9f, -6.1f), 3), (new Vector2(-7.8f, -4.4f), 3), (new Vector2(-5.1f, -4.4f), 1),
            (new Vector2(-3f, -6f), 3),
            // 水路の上（反対側）
            (new Vector2(14.2f, -9.1f), 3), (new Vector2(12.3f, -7.2f), 1), (new Vector2(9.9f, -6.1f), 3), (new Vector2(7.8f, -4.4f), 3), (new Vector2(5.1f, -4.4f), 1),
            (new Vector2(3f, -6f), 3),
            // 梯子
            (new Vector2(-30f, -7f), 1), (new Vector2(-30f, -4.4f), 1), (new Vector2(-30f, -1.8f), 1), (new Vector2(-30f, 0.9f), 1), (new Vector2(-30f, 3.5f), 3),
            // 梯子（反対側）
            (new Vector2(30f, -7f), 1), (new Vector2(30f, -4.4f), 1), (new Vector2(30f, -1.8f), 1), (new Vector2(30f, 0.9f), 1), (new Vector2(30f, 3.5f), 3),
            // 路地のジャンプ台
            (new Vector2(-6f, 3.2f), 1), (new Vector2(-6f, 6.3f), 1), (new Vector2(-6f, 9.3f), 1), (new Vector2(-6f, 12.4f), 3),
            // 路地のジャンプ台（反対側）
            (new Vector2(6f, 3.2f), 1), (new Vector2(6f, 6.3f), 1), (new Vector2(6f, 9.3f), 1), (new Vector2(6f, 12.4f), 3),
            // 居酒屋の屋根へ
            (new Vector2(-32f, 0.9f), 1), (new Vector2(-34.7f, 0.9f), 1), (new Vector2(-37.1f, 1.2f), 1), (new Vector2(-37.4f, 3.8f), 1), (new Vector2(-37.4f, 6.5f), 1),
            (new Vector2(-37.4f, 9.2f), 1), (new Vector2(-37.4f, 11.9f), 1), (new Vector2(-38.5f, 14.2f), 1), (new Vector2(-41.1f, 14.4f), 1),
            // アパートの屋上へ
            (new Vector2(32f, 0.9f), 1), (new Vector2(34.8f, 0.9f), 1), (new Vector2(37.2f, 1.4f), 1), (new Vector2(37.4f, 4.1f), 1), (new Vector2(37.4f, 6.9f), 1),
            (new Vector2(37.4f, 9.7f), 1), (new Vector2(37.4f, 12.4f), 1), (new Vector2(37.4f, 15.2f), 1), (new Vector2(38.1f, 17.8f), 1), (new Vector2(40.6f, 18.5f), 1),
            // 居酒屋の屋上から
            (new Vector2(-34.2f, 13.4f), 1), (new Vector2(-32f, 12.2f), 1), (new Vector2(-29.5f, 11.7f), 3), (new Vector2(-27.2f, 12.7f), 1), (new Vector2(-25.9f, 17.4f), 1),
            (new Vector2(-27.5f, 19.2f), 1),
            // アパートの屋上から
            (new Vector2(36.3f, 16.9f), 1), (new Vector2(33.6f, 17.2f), 1), (new Vector2(31.7f, 15.1f), 1), (new Vector2(28.9f, 14.9f), 3), (new Vector2(27.1f, 19.5f), 1),
            (new Vector2(29.3f, 21.1f), 1),
            // てっぺんのアンカー
            (new Vector2(0f, 30f), 1), (new Vector2(0f, 33.5f), 20),
            // 通りの物陰（左）
            (new Vector2(-16.8f, 0.9f), 1), (new Vector2(-17.6f, 3.3f), 1), (new Vector2(-19.1f, 5.4f), 1), (new Vector2(-20.5f, 4.7f), 1), (new Vector2(-22.7f, 5.8f), 1),
            (new Vector2(-25.2f, 5f), 1), (new Vector2(-27f, 3.1f), 1), (new Vector2(-28.4f, 0.9f), 1),
            // 通りの物陰（右）
            (new Vector2(15.6f, 0.9f), 1), (new Vector2(16.6f, 3.4f), 1), (new Vector2(17.6f, 5.7f), 1), (new Vector2(20.1f, 5.2f), 1), (new Vector2(23.1f, 6.6f), 1),
            (new Vector2(25.5f, 5.4f), 1), (new Vector2(27.2f, 3.3f), 1),
        };

        public static readonly (Vector2, int)[] Aquarium =
        {
            // 大水槽の上の振り子
            (new Vector2(-15.9f, 21.5f), 1), (new Vector2(-14.1f, 23.3f), 1), (new Vector2(-11.7f, 24f), 3), (new Vector2(-9.3f, 24.6f), 1), (new Vector2(-7.5f, 26.4f), 1),
            (new Vector2(-5.7f, 28.2f), 1), (new Vector2(-3.4f, 29f), 20),
            // 大水槽の上の振り子（反対側）
            (new Vector2(15.9f, 21.5f), 1), (new Vector2(14.1f, 23.3f), 1), (new Vector2(11.7f, 24f), 3), (new Vector2(9.3f, 24.6f), 1), (new Vector2(7.5f, 26.4f), 1),
            (new Vector2(5.7f, 28.2f), 1), (new Vector2(3.4f, 29f), 20),
            // 水中トンネル
            (new Vector2(-22f, 0.9f), 1), (new Vector2(-19.3f, 0.9f), 1), (new Vector2(-16.6f, 0.9f), 1), (new Vector2(-13.8f, 0.9f), 1), (new Vector2(-11.6f, 1.8f), 1),
            (new Vector2(-9.3f, 3.3f), 3), (new Vector2(-6.7f, 2.8f), 1), (new Vector2(-4.8f, 0.9f), 1), (new Vector2(-2.1f, 0.9f), 1), (new Vector2(3.2f, 1.8f), 1),
            (new Vector2(5.1f, 3.8f), 1), (new Vector2(6f, 6.3f), 1), (new Vector2(7.8f, 8f), 3), (new Vector2(10.1f, 6.7f), 1), (new Vector2(11.8f, 4.5f), 1),
            (new Vector2(12.8f, 2.1f), 1), (new Vector2(14.6f, 0.9f), 1), (new Vector2(17.3f, 0.9f), 1), (new Vector2(20f, 0.9f), 1),
            // クラゲの水槽
            (new Vector2(-42.8f, -2.2f), 1), (new Vector2(-42f, -4.8f), 1), (new Vector2(-39.9f, -6.5f), 1), (new Vector2(-37.4f, -7.2f), 20), (new Vector2(-34.6f, -7.2f), 1),
            (new Vector2(-32.1f, -6.5f), 1), (new Vector2(-30f, -4.8f), 1), (new Vector2(-29.2f, -2.2f), 1),
            // 跳ね板から棚へ
            (new Vector2(-24.1f, 2f), 1), (new Vector2(-25.3f, 4.5f), 1), (new Vector2(-26.6f, 6.9f), 1), (new Vector2(-28.3f, 9f), 1), (new Vector2(-29.9f, 11.1f), 3),
            (new Vector2(-32.2f, 10.9f), 1),
            // 棚から大水槽の上へ
            (new Vector2(-34f, 12.3f), 1), (new Vector2(-31.4f, 12.8f), 1), (new Vector2(-28.7f, 12.8f), 1), (new Vector2(-26.5f, 14.4f), 1), (new Vector2(-25.6f, 16.9f), 20),
            (new Vector2(-26.5f, 19.4f), 1),
            // 棚から高い棚へ
            (new Vector2(-34f, 10.4f), 1), (new Vector2(-38.6f, 12.8f), 1), (new Vector2(-39.8f, 14.5f), 1), (new Vector2(-40.2f, 17.2f), 1), (new Vector2(-40.2f, 19.9f), 1),
            (new Vector2(-38.9f, 18.4f), 1), (new Vector2(-41.1f, 13.4f), 1), (new Vector2(-42.2f, 11f), 1), (new Vector2(-43.3f, 8.5f), 1), (new Vector2(-44.3f, 6f), 1),
            (new Vector2(-45.3f, 3.5f), 1),
            // 高い棚から外へ
            (new Vector2(-44f, 22.4f), 1), (new Vector2(-46f, 24.3f), 1), (new Vector2(-48.6f, 24.8f), 3), (new Vector2(-51f, 25.8f), 1), (new Vector2(-52.8f, 27.9f), 1),
            (new Vector2(-53.8f, 30.4f), 1), (new Vector2(-53.8f, 33.2f), 20),
            // 高い棚から大水槽の上へ
            (new Vector2(-38f, 22.4f), 1), (new Vector2(-36.1f, 24.3f), 1), (new Vector2(-33.5f, 24.9f), 1), (new Vector2(-31.4f, 23.3f), 1), (new Vector2(-29.3f, 21.7f), 1),
            (new Vector2(-26.8f, 20.9f), 3), (new Vector2(-24.1f, 21.1f), 1), (new Vector2(-21.8f, 22.3f), 1), (new Vector2(-20f, 24.2f), 1), (new Vector2(-19f, 26.7f), 1),
            (new Vector2(-19f, 29.4f), 1), (new Vector2(-20.1f, 31.7f), 1),
            // てっぺんのアンカー
            (new Vector2(0f, 24.2f), 1), (new Vector2(0f, 26f), 1), (new Vector2(0f, 28.8f), 1), (new Vector2(0f, 31.5f), 1), (new Vector2(0f, 34.2f), 1),
            (new Vector2(0f, 37f), 20),
            // 大水槽から右の岩棚へ
            (new Vector2(18.6f, 21.5f), 1), (new Vector2(20.5f, 23.4f), 1), (new Vector2(23f, 23.9f), 1), (new Vector2(25.3f, 22.7f), 1), (new Vector2(27f, 20.6f), 1),
            (new Vector2(28.3f, 18.3f), 1), (new Vector2(29.5f, 15.9f), 1),
            // 岩棚の振り子
            (new Vector2(35.5f, 13.4f), 1), (new Vector2(37.6f, 15.4f), 1), (new Vector2(40.3f, 15.7f), 1), (new Vector2(43.2f, 15.6f), 3), (new Vector2(45.5f, 17.1f), 1),
            (new Vector2(46.6f, 19.7f), 1), (new Vector2(45.8f, 22.3f), 20),
            // 氷の上を滑る
            (new Vector2(23f, 0.9f), 1), (new Vector2(25.7f, 0.9f), 1), (new Vector2(28.4f, 0.9f), 1), (new Vector2(31.2f, 0.9f), 1), (new Vector2(33.9f, 0.9f), 1),
            (new Vector2(36.6f, 0.9f), 3), (new Vector2(42f, 0.9f), 1), (new Vector2(44.5f, 1.4f), 1), (new Vector2(46.6f, 3.1f), 20), (new Vector2(46.6f, 1f), 1),
            // 氷から岩棚へ
            (new Vector2(23.8f, 2.8f), 1), (new Vector2(25.7f, 4.4f), 1), (new Vector2(28.2f, 4.6f), 1), (new Vector2(29f, 7f), 1), (new Vector2(29.6f, 9.5f), 1),
            (new Vector2(28.6f, 11.1f), 1), (new Vector2(26.2f, 11.4f), 1), (new Vector2(25.7f, 13.8f), 1), (new Vector2(28.1f, 13.4f), 1),
            // 入口の外
            (new Vector2(-49.1f, 2.8f), 1), (new Vector2(-51.8f, 3.3f), 1), (new Vector2(-53.9f, 3.8f), 1), (new Vector2(-52.8f, 4.9f), 20), (new Vector2(-48.9f, 0.9f), 1),
            // 岩棚から大水槽の上へ
            (new Vector2(23.8f, 15.9f), 1), (new Vector2(21.4f, 15.8f), 3), (new Vector2(19.3f, 17f), 1), (new Vector2(18.4f, 19.1f), 20),
        };

        public static readonly (Vector2, int)[] Athletic =
        {
            // 風の谷
            (new Vector2(-7.5f, 0.9f), 1), (new Vector2(-10.1f, 0.5f), 3), (new Vector2(-12.7f, 0.9f), 1), (new Vector2(-14.7f, 2.7f), 20), (new Vector2(-16.5f, 4.6f), 1),
            (new Vector2(-18.9f, 5.6f), 1),
            // 風の谷（反対側）
            (new Vector2(7.5f, 0.9f), 1), (new Vector2(10.1f, 0.5f), 3), (new Vector2(12.7f, 0.9f), 1), (new Vector2(14.7f, 2.7f), 20), (new Vector2(16.5f, 4.6f), 1),
            (new Vector2(18.9f, 5.6f), 1),
            // 島のジャンプ台から加速リングへ
            (new Vector2(-20.4f, 5.6f), 1), (new Vector2(-19.1f, 8.1f), 1), (new Vector2(-17.7f, 10.4f), 1), (new Vector2(-15.4f, 11.9f), 1), (new Vector2(-12.8f, 12.9f), 3),
            (new Vector2(-10.7f, 12.2f), 1),
            // 島のジャンプ台から加速リングへ（反対側）
            (new Vector2(20.4f, 5.6f), 1), (new Vector2(19.1f, 8.1f), 1), (new Vector2(17.7f, 10.4f), 1), (new Vector2(15.4f, 11.9f), 1), (new Vector2(12.8f, 12.9f), 3),
            (new Vector2(10.7f, 12.2f), 1),
            // 飛び石
            (new Vector2(-20.5f, 9.5f), 1), (new Vector2(-22f, 11.8f), 1), (new Vector2(-23.3f, 10.4f), 1), (new Vector2(-23.2f, 7.5f), 3), (new Vector2(-24.7f, 9.6f), 1),
            (new Vector2(-26.7f, 12f), 3), (new Vector2(-25f, 14.1f), 1), (new Vector2(-23.7f, 15.6f), 3), (new Vector2(-22.1f, 17.4f), 1), (new Vector2(-19.8f, 18.9f), 1),
            (new Vector2(-18.1f, 19.9f), 3), (new Vector2(-16.9f, 21.4f), 1), (new Vector2(-14.5f, 22.8f), 1), (new Vector2(-12.1f, 24.3f), 20), (new Vector2(-9.4f, 23.8f), 1),
            (new Vector2(-7.8f, 21.4f), 1),
            // 飛び石（反対側）
            (new Vector2(20.5f, 9.5f), 1), (new Vector2(22f, 11.8f), 1), (new Vector2(23.3f, 10.4f), 1), (new Vector2(23.2f, 7.5f), 3), (new Vector2(24.7f, 9.6f), 1),
            (new Vector2(26.7f, 12f), 3), (new Vector2(25f, 14.1f), 1), (new Vector2(23.7f, 15.6f), 3), (new Vector2(22.1f, 17.4f), 1), (new Vector2(19.8f, 18.9f), 1),
            (new Vector2(18.1f, 19.9f), 3), (new Vector2(16.9f, 21.4f), 1), (new Vector2(14.5f, 22.8f), 1), (new Vector2(12.1f, 24.3f), 20), (new Vector2(9.4f, 23.8f), 1),
            (new Vector2(7.8f, 21.4f), 1),
            // 外の振り子
            (new Vector2(-28.6f, 3.4f), 1), (new Vector2(-30.5f, 5.2f), 1), (new Vector2(-33f, 5.9f), 1), (new Vector2(-35.1f, 4.4f), 1), (new Vector2(-37.7f, 4f), 3),
            (new Vector2(-40f, 5.2f), 1), (new Vector2(-41f, 7.6f), 1), (new Vector2(-40.6f, 10.2f), 1), (new Vector2(-39.3f, 12.4f), 20),
            // 外の振り子（反対側）
            (new Vector2(28.6f, 3.4f), 1), (new Vector2(30.5f, 5.2f), 1), (new Vector2(33f, 5.9f), 1), (new Vector2(35.1f, 4.4f), 1), (new Vector2(37.7f, 4f), 3),
            (new Vector2(40f, 5.2f), 1), (new Vector2(41f, 7.6f), 1), (new Vector2(40.6f, 10.2f), 1), (new Vector2(39.3f, 12.4f), 20),
            // 上の振り子
            (new Vector2(-24.4f, 17.9f), 1), (new Vector2(-23.8f, 20.5f), 3), (new Vector2(-25.3f, 22.6f), 1), (new Vector2(-27.8f, 22f), 20),
            // 上の振り子（反対側）
            (new Vector2(24.4f, 17.9f), 1), (new Vector2(23.8f, 20.5f), 3), (new Vector2(25.3f, 22.6f), 1), (new Vector2(27.8f, 22f), 20),
            // てっぺんの渡り
            (new Vector2(-6.8f, 23.5f), 1), (new Vector2(-4.3f, 23.8f), 3), (new Vector2(-2.1f, 22.6f), 1), (new Vector2(0.3f, 22.2f), 20),
            // てっぺんの渡り（反対側）
            (new Vector2(6.8f, 23.5f), 1), (new Vector2(4.3f, 23.8f), 3), (new Vector2(2.1f, 22.6f), 1),
            // 土台の裏
            (new Vector2(-10f, -2f), 1), (new Vector2(-8.3f, -3.9f), 1), (new Vector2(-6.4f, -5.7f), 1), (new Vector2(-3.9f, -6.2f), 3), (new Vector2(-1.5f, -5.3f), 1),
            (new Vector2(0.1f, -3.3f), 3),
            // 土台の裏（反対側）
            (new Vector2(10f, -2f), 1), (new Vector2(8.3f, -3.9f), 1), (new Vector2(6.4f, -5.7f), 1), (new Vector2(3.9f, -6.2f), 3), (new Vector2(1.5f, -5.3f), 1),
            // 島の裏
            (new Vector2(-30.5f, -1f), 1), (new Vector2(-28.7f, -3f), 3), (new Vector2(-26.3f, -4f), 1), (new Vector2(-21.5f, -2.4f), 1), (new Vector2(-20.1f, -0.2f), 1),
            (new Vector2(-24.7f, -4f), 20), (new Vector2(-22.9f, -3.4f), 1),
            // 島の裏（反対側）
            (new Vector2(30.5f, -1f), 1), (new Vector2(28.7f, -3f), 3), (new Vector2(26.3f, -4f), 1), (new Vector2(21.5f, -2.4f), 1), (new Vector2(20.1f, -0.2f), 1),
            (new Vector2(24.7f, -4f), 20), (new Vector2(22.9f, -3.4f), 1),
            // 中央の柱
            (new Vector2(0f, 11.6f), 1), (new Vector2(0f, 14.3f), 3), (new Vector2(0f, 17f), 1), (new Vector2(0f, 19.7f), 1),
        };

        public static readonly (Vector2, int)[] CityDay =
        {
            // 谷を越えて、発射台で高いビルへ
            (new Vector2(-7.2f, 0.9f), 1), (new Vector2(-9.4f, 2.4f), 1), (new Vector2(-12.1f, 2.6f), 1), (new Vector2(-14.8f, 2.6f), 3), (new Vector2(-17.1f, 4.2f), 1),
            (new Vector2(-18.1f, 6.7f), 1), (new Vector2(-20f, 8.6f), 1), (new Vector2(-22.6f, 8.6f), 3), (new Vector2(-24.8f, 7f), 1), (new Vector2(-26.4f, 5f), 1),
            (new Vector2(-27.4f, 7.6f), 1), (new Vector2(-28.4f, 10.1f), 1), (new Vector2(-29.6f, 12.6f), 1), (new Vector2(-31.1f, 14.9f), 1), (new Vector2(-32.8f, 17f), 1),
            (new Vector2(-35.3f, 18f), 20), (new Vector2(-35.9f, 15.9f), 1),
            // 谷を越えて、発射台で高いビルへ（反対側）
            (new Vector2(7.2f, 0.9f), 1), (new Vector2(9.4f, 2.4f), 1), (new Vector2(12.1f, 2.6f), 1), (new Vector2(14.8f, 2.6f), 3), (new Vector2(17.1f, 4.2f), 1),
            (new Vector2(18.1f, 6.7f), 1), (new Vector2(20f, 8.6f), 1), (new Vector2(22.6f, 8.6f), 3), (new Vector2(24.8f, 7f), 1), (new Vector2(26.4f, 5f), 1),
            (new Vector2(27.4f, 7.6f), 1), (new Vector2(28.4f, 10.1f), 1), (new Vector2(29.6f, 12.6f), 1), (new Vector2(31.1f, 14.9f), 1), (new Vector2(32.8f, 17f), 1),
            (new Vector2(35.3f, 18f), 20), (new Vector2(35.9f, 15.9f), 1),
            // 高いビルの上の振り子
            (new Vector2(-43.5f, 17.9f), 1), (new Vector2(-42.2f, 20f), 1), (new Vector2(-39.7f, 20.2f), 1), (new Vector2(-37.1f, 20.1f), 3), (new Vector2(-34.7f, 21f), 1),
            (new Vector2(-32.9f, 22.9f), 1), (new Vector2(-32f, 25.3f), 1), (new Vector2(-32.4f, 27.8f), 1),
            // 高いビルの上の振り子（反対側）
            (new Vector2(43.5f, 17.9f), 1), (new Vector2(42.2f, 20f), 1), (new Vector2(39.7f, 20.2f), 1), (new Vector2(37.1f, 20.1f), 3), (new Vector2(34.7f, 21f), 1),
            (new Vector2(32.9f, 22.9f), 1), (new Vector2(32f, 25.3f), 1), (new Vector2(32.4f, 27.8f), 1),
            // 屋上のジャンプ台から外へ
            (new Vector2(-41.8f, 23.5f), 1), (new Vector2(-43.8f, 25.1f), 1), (new Vector2(-45.4f, 24.4f), 20), (new Vector2(-44.4f, 22f), 1), (new Vector2(-40.5f, 18.9f), 1),
            // 屋上のジャンプ台から外へ（反対側）
            (new Vector2(41.8f, 23.5f), 1), (new Vector2(43.8f, 25.1f), 1), (new Vector2(45.4f, 24.4f), 20), (new Vector2(44.4f, 22f), 1), (new Vector2(40.5f, 18.9f), 1),
            // 加速リングで谷の上へ
            (new Vector2(-34.4f, 15.9f), 1), (new Vector2(-28.3f, 11.7f), 3), (new Vector2(-26.4f, 10.1f), 1), (new Vector2(-22.8f, 6.6f), 1), (new Vector2(-21f, 4.9f), 1),
            // 加速リングで谷の上へ（反対側）
            (new Vector2(34.4f, 15.9f), 1), (new Vector2(28.3f, 11.7f), 3), (new Vector2(26.4f, 10.1f), 1), (new Vector2(22.8f, 6.6f), 1), (new Vector2(21f, 4.9f), 1),
            // 上の橋
            (new Vector2(-21f, 13.4f), 1), (new Vector2(-22.5f, 15.6f), 1), (new Vector2(-25.1f, 15.6f), 1), (new Vector2(-26.7f, 13.4f), 1), (new Vector2(-31f, 10.2f), 20),
            (new Vector2(-33.7f, 10.2f), 1), (new Vector2(-34.6f, 8.3f), 1),
            // 上の橋（反対側）
            (new Vector2(21f, 13.4f), 1), (new Vector2(22.5f, 15.6f), 1), (new Vector2(25.1f, 15.6f), 1), (new Vector2(26.7f, 13.4f), 1), (new Vector2(31f, 10.2f), 20),
            (new Vector2(33.7f, 10.2f), 1), (new Vector2(34.6f, 8.3f), 1),
            // 大きなアーチ
            (new Vector2(-25.4f, 22.4f), 1), (new Vector2(-23.4f, 24.3f), 1), (new Vector2(-21.4f, 26.3f), 3), (new Vector2(-19.3f, 28.1f), 1), (new Vector2(-16.8f, 29.2f), 20),
            (new Vector2(-14f, 28.9f), 1), (new Vector2(-11.8f, 27.2f), 1), (new Vector2(-10.8f, 24.7f), 3), (new Vector2(-11.1f, 21.9f), 1), (new Vector2(-12.9f, 19.8f), 1),
            // 大きなアーチ（反対側）
            (new Vector2(25.4f, 22.4f), 1), (new Vector2(23.4f, 24.3f), 1), (new Vector2(21.4f, 26.3f), 3), (new Vector2(19.3f, 28.1f), 1), (new Vector2(16.8f, 29.2f), 20),
            (new Vector2(14f, 28.9f), 1), (new Vector2(11.8f, 27.2f), 1), (new Vector2(10.8f, 24.7f), 3), (new Vector2(11.1f, 21.9f), 1), (new Vector2(12.9f, 19.8f), 1),
            // 中央の柱
            (new Vector2(0f, 11.3f), 3), (new Vector2(0f, 14.3f), 1), (new Vector2(0f, 17.4f), 1), (new Vector2(0f, 20.4f), 3),
            // てっぺんの渡り
            (new Vector2(-6f, 28.5f), 1), (new Vector2(-4.4f, 30.7f), 1), (new Vector2(-1.7f, 30.5f), 3), (new Vector2(1f, 29.9f), 1), (new Vector2(3.9f, 29.5f), 3),
            (new Vector2(6.5f, 28.5f), 1),
            // 屋上から真上へ
            (new Vector2(0f, 28.5f), 1), (new Vector2(0f, 31f), 1), (new Vector2(0f, 33.6f), 1), (new Vector2(0f, 36.1f), 20),
            // 隠れ家の入口（下向きの風）
            (new Vector2(-11.4f, 0.2f), 1), (new Vector2(-9.8f, -1.8f), 1), (new Vector2(-9.4f, -4.3f), 3), (new Vector2(-8.4f, -6.6f), 3), (new Vector2(-7f, -8.9f), 20),
            (new Vector2(-4.5f, -9.1f), 1), (new Vector2(-1.9f, -9.1f), 3),
            // 隠れ家の出口（上昇気流）
            (new Vector2(2f, -9.1f), 3), (new Vector2(4.6f, -9.1f), 1), (new Vector2(7.3f, -9.1f), 20), (new Vector2(9.8f, -8.6f), 1), (new Vector2(11.5f, -6.6f), 1),
            (new Vector2(12.8f, -4.3f), 1), (new Vector2(14.1f, -2.1f), 3), (new Vector2(15.4f, 0.3f), 1), (new Vector2(16.7f, 2.6f), 1), (new Vector2(16.8f, 8.6f), 1),
        };

        public static readonly (Vector2, int)[] CityNight =
        {
            // 谷を越える振り子
            (new Vector2(-8.2f, 0.9f), 1), (new Vector2(-10f, 2.7f), 1), (new Vector2(-12.5f, 3.4f), 1), (new Vector2(-15.1f, 3.6f), 3), (new Vector2(-16.9f, 5.5f), 1),
            (new Vector2(-18.1f, 7.8f), 1),
            // 谷を越える振り子（反対側）
            (new Vector2(8.2f, 0.9f), 1), (new Vector2(10f, 2.7f), 1), (new Vector2(12.5f, 3.4f), 1), (new Vector2(15.1f, 3.6f), 3), (new Vector2(16.9f, 5.5f), 1),
            (new Vector2(18.1f, 7.8f), 1),
            // ジャンプ台から中段へ
            (new Vector2(-26.2f, 8.4f), 1), (new Vector2(-27.3f, 10.8f), 1), (new Vector2(-30.4f, 14.9f), 1), (new Vector2(-32.9f, 15.7f), 1), (new Vector2(-35.5f, 15.9f), 1),
            (new Vector2(-28.7f, 13.6f), 3), (new Vector2(-26.5f, 12.2f), 1), (new Vector2(-24.5f, 10.5f), 20), (new Vector2(-18.9f, 4.9f), 1),
            // ジャンプ台から中段へ（反対側）
            (new Vector2(26.2f, 8.4f), 1), (new Vector2(27.3f, 10.8f), 1), (new Vector2(30.4f, 14.9f), 1), (new Vector2(32.9f, 15.7f), 1), (new Vector2(35.5f, 15.9f), 1),
            (new Vector2(28.7f, 13.6f), 3), (new Vector2(26.5f, 12.2f), 1), (new Vector2(24.5f, 10.5f), 20), (new Vector2(18.9f, 4.9f), 1),
            // 上昇気流の谷
            (new Vector2(-29.7f, 5.1f), 1), (new Vector2(-31.6f, 6.5f), 1), (new Vector2(-32.2f, 8.7f), 1), (new Vector2(-32.6f, 10.2f), 1),
            // 上昇気流の谷（反対側）
            (new Vector2(29.7f, 5.1f), 1), (new Vector2(31.6f, 6.5f), 1), (new Vector2(32.2f, 8.7f), 1), (new Vector2(32.6f, 10.2f), 1),
            // 高いビルの上の振り子
            (new Vector2(-43.5f, 17.9f), 1), (new Vector2(-42.2f, 20f), 1), (new Vector2(-34.7f, 21f), 3), (new Vector2(-32.9f, 22.9f), 1), (new Vector2(-32f, 25.3f), 1),
            (new Vector2(-32.4f, 27.8f), 1),
            // 高いビルの上の振り子（反対側）
            (new Vector2(43.5f, 17.9f), 1), (new Vector2(42.2f, 20f), 1), (new Vector2(34.7f, 21f), 3), (new Vector2(32.9f, 22.9f), 1), (new Vector2(32f, 25.3f), 1),
            (new Vector2(32.4f, 27.8f), 1),
            // 高いビルから外へ
            (new Vector2(-45f, 20.1f), 1), (new Vector2(-47.6f, 20.1f), 1), (new Vector2(-49.7f, 19.9f), 20), (new Vector2(-49.3f, 21.5f), 1), (new Vector2(-45.3f, 17.9f), 1),
            // 高いビルから外へ（反対側）
            (new Vector2(45f, 20.1f), 1), (new Vector2(47.6f, 20.1f), 1), (new Vector2(49.7f, 19.9f), 20), (new Vector2(49.3f, 21.5f), 1), (new Vector2(45.3f, 17.9f), 1),
            // 加速リングの橋
            (new Vector2(-34.4f, 18.2f), 1), (new Vector2(-31.6f, 18.4f), 1), (new Vector2(-28.8f, 17.7f), 1), (new Vector2(-26.1f, 16.6f), 3), (new Vector2(-23.7f, 15.1f), 1),
            (new Vector2(-21.4f, 13.4f), 1),
            // 加速リングの橋（反対側）
            (new Vector2(34.4f, 18.2f), 1), (new Vector2(31.6f, 18.4f), 1), (new Vector2(28.8f, 17.7f), 1), (new Vector2(26.1f, 16.6f), 3), (new Vector2(23.7f, 15.1f), 1),
            (new Vector2(21.4f, 13.4f), 1),
            // 大きなアーチ
            (new Vector2(-25.4f, 22.4f), 1), (new Vector2(-23.4f, 24.3f), 1), (new Vector2(-21.4f, 26.3f), 3), (new Vector2(-19.3f, 28.1f), 1), (new Vector2(-16.8f, 29.2f), 20),
            (new Vector2(-14f, 28.9f), 1), (new Vector2(-11.8f, 27.2f), 1), (new Vector2(-10.8f, 24.7f), 3), (new Vector2(-11.1f, 21.9f), 1), (new Vector2(-12.9f, 19.8f), 1),
            // 大きなアーチ（反対側）
            (new Vector2(25.4f, 22.4f), 1), (new Vector2(23.4f, 24.3f), 1), (new Vector2(21.4f, 26.3f), 3), (new Vector2(19.3f, 28.1f), 1), (new Vector2(16.8f, 29.2f), 20),
            (new Vector2(14f, 28.9f), 1), (new Vector2(11.8f, 27.2f), 1), (new Vector2(10.8f, 24.7f), 3), (new Vector2(11.1f, 21.9f), 1), (new Vector2(12.9f, 19.8f), 1),
            // 中央の跳ね板
            (new Vector2(-14f, 13.4f), 1), (new Vector2(-12.5f, 15.6f), 1), (new Vector2(-10.2f, 16.8f), 1), (new Vector2(-7.9f, 18.3f), 1), (new Vector2(-5.3f, 17.8f), 1),
            (new Vector2(-3.3f, 15.9f), 1), (new Vector2(-2f, 13.9f), 1), (new Vector2(-2.6f, 17.6f), 20), (new Vector2(-0.3f, 16.1f), 1), (new Vector2(1.4f, 13.9f), 1),
            (new Vector2(3.9f, 14.7f), 1), (new Vector2(6.6f, 15.3f), 1), (new Vector2(9.3f, 15.6f), 1), (new Vector2(12.1f, 15.3f), 1), (new Vector2(14.8f, 14.6f), 1),
            (new Vector2(17.3f, 13.5f), 1),
            // てっぺんの渡り
            (new Vector2(-6f, 28.5f), 1), (new Vector2(-4.4f, 30.7f), 1), (new Vector2(-1.7f, 30.5f), 3), (new Vector2(1f, 29.9f), 1), (new Vector2(3.9f, 29.5f), 3),
            (new Vector2(6.5f, 28.5f), 1),
            // 屋上から真上へ
            (new Vector2(0f, 28.5f), 1), (new Vector2(0f, 31f), 1), (new Vector2(0f, 33.6f), 1), (new Vector2(0f, 36.1f), 20),
            // 隠れ家
            (new Vector2(-9.8f, 0.9f), 1), (new Vector2(-10.9f, -1f), 1), (new Vector2(-10f, -3.3f), 1), (new Vector2(-9.4f, -5.7f), 1), (new Vector2(-8.9f, -8.2f), 1),
            (new Vector2(-7f, -9.1f), 20), (new Vector2(-4.5f, -9.1f), 1), (new Vector2(-2f, -9.1f), 3),
            // 隠れ家（反対側）
            (new Vector2(9.8f, 0.9f), 1), (new Vector2(10.9f, -1f), 1), (new Vector2(10f, -3.3f), 1), (new Vector2(9.4f, -5.7f), 1), (new Vector2(8.9f, -8.2f), 1),
            (new Vector2(7f, -9.1f), 20), (new Vector2(4.5f, -9.1f), 1), (new Vector2(2f, -9.1f), 3),
        };

        public static readonly (Vector2, int)[] Forest =
        {
            // 川を越える
            (new Vector2(-10.5f, 0.9f), 1), (new Vector2(-8.5f, 2.8f), 1), (new Vector2(-5.9f, 3.3f), 1), (new Vector2(-3.4f, 2.4f), 1), (new Vector2(-0.6f, 2.4f), 3),
            (new Vector2(1.8f, 3.5f), 1), (new Vector2(3.7f, 5.4f), 1), (new Vector2(5.1f, 7.8f), 1), (new Vector2(7f, 9.8f), 1), (new Vector2(9.5f, 10.7f), 20),
            (new Vector2(11.8f, 9.5f), 1), (new Vector2(12.1f, 6.9f), 1), (new Vector2(11.9f, 4.1f), 1), (new Vector2(11.9f, 1.4f), 1),
            // 川底
            (new Vector2(-8.5f, -5f), 1), (new Vector2(-5.7f, -5.6f), 3), (new Vector2(-2.9f, -6f), 1), (new Vector2(0f, -6f), 20), (new Vector2(2.9f, -6f), 1),
            (new Vector2(5.7f, -5.6f), 3), (new Vector2(8.5f, -5f), 1),
            // 川の上の振り子
            (new Vector2(22.4f, 0.9f), 1), (new Vector2(20.4f, 2.8f), 1), (new Vector2(17.8f, 3.3f), 1), (new Vector2(10.1f, 3.6f), 1), (new Vector2(8.5f, 5.9f), 1),
            (new Vector2(8.2f, 8.6f), 1),
            // 幹の中へ
            (new Vector2(-22f, 0.9f), 1), (new Vector2(-24.7f, 0.9f), 1), (new Vector2(-27.3f, 0.9f), 1), (new Vector2(-30f, 0.9f), 1), (new Vector2(-32.6f, 0.9f), 1),
            (new Vector2(-34.2f, 2.6f), 1), (new Vector2(-32.9f, 4.6f), 1), (new Vector2(-30.6f, 5.9f), 1), (new Vector2(-32.3f, 7.3f), 1), (new Vector2(-34.3f, 8.9f), 1),
            (new Vector2(-36.7f, 9.9f), 1), (new Vector2(-39.1f, 8.9f), 1),
            // 幹の中をのぼる
            (new Vector2(-32.7f, 10.4f), 1), (new Vector2(-33.7f, 12.9f), 3),
            // 幹の中をのぼる（上）
            (new Vector2(-36f, 12.9f), 1), (new Vector2(-37.3f, 15f), 1), (new Vector2(-37f, 17f), 1), (new Vector2(-38.2f, 18.2f), 1), (new Vector2(-39.9f, 18.5f), 20),
            (new Vector2(-38.6f, 20.4f), 1), (new Vector2(-36.7f, 22.1f), 1), (new Vector2(-34.3f, 21.9f), 1),
            // 左の枝
            (new Vector2(-48.9f, 12.9f), 1), (new Vector2(-51f, 14.5f), 1), (new Vector2(-53.6f, 15.4f), 3), (new Vector2(-53.8f, 20.5f), 1), (new Vector2(-53f, 23.1f), 20),
            // 右の枝から搬器へ
            (new Vector2(-19.9f, 21.9f), 1), (new Vector2(-18.1f, 23.7f), 1), (new Vector2(-15.8f, 24.4f), 1), (new Vector2(-13.2f, 24.2f), 1), (new Vector2(-10.9f, 25.1f), 1),
            (new Vector2(-9.1f, 26.8f), 1), (new Vector2(-8.2f, 29.2f), 1), (new Vector2(-8.5f, 31.7f), 20),
            // 樹冠の上
            (new Vector2(-41.1f, 39.4f), 1), (new Vector2(-39.4f, 39.4f), 1), (new Vector2(-34f, 39.4f), 1), (new Vector2(-31.3f, 39.4f), 3), (new Vector2(-28.6f, 39.4f), 1),
            (new Vector2(-25.9f, 39.4f), 1), (new Vector2(-23.3f, 39.4f), 1), (new Vector2(-20.9f, 38.2f), 1), (new Vector2(-18.5f, 37.4f), 1), (new Vector2(-16f, 37.9f), 1),
            (new Vector2(-14f, 39.6f), 1), (new Vector2(-11.4f, 39.7f), 3), (new Vector2(-9f, 38.3f), 1), (new Vector2(-7f, 36.6f), 1), (new Vector2(-5.4f, 34.4f), 1),
            (new Vector2(-4.6f, 31.9f), 20), (new Vector2(-4.4f, 29.2f), 1), (new Vector2(-5f, 26.6f), 1),
            // ロープウェイ
            (new Vector2(-14f, 27f), 1), (new Vector2(-7.1f, 24.9f), 1), (new Vector2(-3.7f, 23.8f), 1), (new Vector2(-0.3f, 22.8f), 3), (new Vector2(3.1f, 21.7f), 1),
            (new Vector2(6.6f, 20.7f), 1), (new Vector2(10f, 19.6f), 1), (new Vector2(16.9f, 17.5f), 3), (new Vector2(20.3f, 16.4f), 1), (new Vector2(23.7f, 15.4f), 1),
            (new Vector2(27.1f, 14.3f), 1), (new Vector2(30.6f, 13.3f), 1), (new Vector2(34f, 12.2f), 3),
            // 空の振り子
            (new Vector2(5f, 27f), 1), (new Vector2(6.9f, 25f), 1), (new Vector2(8.3f, 22.7f), 1), (new Vector2(12.7f, 19.5f), 3), (new Vector2(15.4f, 19.5f), 1),
            (new Vector2(18.2f, 19.7f), 20),
            // 右の地面
            (new Vector2(25.1f, 0.9f), 1), (new Vector2(26.9f, 2.7f), 1), (new Vector2(29.4f, 3.4f), 3), (new Vector2(31.7f, 2.2f), 1), (new Vector2(33.4f, 1.6f), 1),
            (new Vector2(35.5f, 3.1f), 1), (new Vector2(40.1f, 1.6f), 1), (new Vector2(41.8f, 2.2f), 1), (new Vector2(44.1f, 3.4f), 20), (new Vector2(46.5f, 2.7f), 1),
            (new Vector2(48.4f, 0.9f), 1),
            // 空の振り子（中）
            (new Vector2(21f, 26f), 1), (new Vector2(22.8f, 23.9f), 1), (new Vector2(24.1f, 21.5f), 1), (new Vector2(26.2f, 19.7f), 1), (new Vector2(29f, 19.5f), 3),
            (new Vector2(31.7f, 20.1f), 1), (new Vector2(34.5f, 20.3f), 20),
            // 空の振り子（右）
            (new Vector2(37f, 24.5f), 1), (new Vector2(38.7f, 22.6f), 1), (new Vector2(39.9f, 20.2f), 1), (new Vector2(41.5f, 18.3f), 1), (new Vector2(44f, 17.5f), 3),
            (new Vector2(46.6f, 17.9f), 1), (new Vector2(49.2f, 18.1f), 20),
        };

        public static readonly (Vector2, int)[] Kitchen =
        {
            // 皿のジャンプ台から輪へ
            (new Vector2(-17.9f, 15.8f), 1), (new Vector2(-20.4f, 16.8f), 1), (new Vector2(-22.8f, 15.8f), 3), (new Vector2(-24.6f, 13.8f), 1), (new Vector2(-26.5f, 11.8f), 1),
            (new Vector2(-28.1f, 9.6f), 20), (new Vector2(-29.7f, 7.4f), 1), (new Vector2(-31.2f, 5.2f), 1), (new Vector2(-32.7f, 2.9f), 1),
            // 皿のジャンプ台から輪へ（反対側）
            (new Vector2(17.9f, 15.8f), 1), (new Vector2(20.4f, 16.8f), 1), (new Vector2(22.8f, 15.8f), 3), (new Vector2(24.6f, 13.8f), 1), (new Vector2(26.5f, 11.8f), 1),
            (new Vector2(28.1f, 9.6f), 20), (new Vector2(29.7f, 7.4f), 1), (new Vector2(31.2f, 5.2f), 1), (new Vector2(32.7f, 2.9f), 1),
            // 天板から皿へ
            (new Vector2(-26.3f, 2.9f), 1), (new Vector2(-24.1f, 4.9f), 1), (new Vector2(-21.7f, 6.5f), 1), (new Vector2(-19.8f, 7.4f), 1),
            // 天板から皿へ（反対側）
            (new Vector2(26.3f, 2.9f), 1), (new Vector2(24.1f, 4.9f), 1), (new Vector2(21.7f, 6.5f), 1), (new Vector2(19.8f, 7.4f), 1),
            // 谷を渡る
            (new Vector2(-8.6f, 0.9f), 1), (new Vector2(-10.5f, 2.7f), 1), (new Vector2(-13f, 3.4f), 1), (new Vector2(-15.2f, 1.9f), 3), (new Vector2(-20.2f, 2f), 1),
            (new Vector2(-21.9f, 4f), 1), (new Vector2(-23.2f, 6.4f), 1), (new Vector2(-24.9f, 8.4f), 1), (new Vector2(-29.4f, 3.3f), 1),
            // 谷を渡る（反対側）
            (new Vector2(8.6f, 0.9f), 1), (new Vector2(10.5f, 2.7f), 1), (new Vector2(13f, 3.4f), 1), (new Vector2(15.2f, 1.9f), 3), (new Vector2(20.2f, 2f), 1),
            (new Vector2(21.9f, 4f), 1), (new Vector2(23.2f, 6.4f), 1), (new Vector2(24.9f, 8.4f), 1), (new Vector2(29.4f, 3.3f), 1),
            // ケーキの段
            (new Vector2(-4.5f, 21.5f), 1), (new Vector2(-4.5f, 24.1f), 1), (new Vector2(-4.4f, 26.7f), 1), (new Vector2(-3.3f, 29f), 1), (new Vector2(-2.1f, 31.3f), 1),
            (new Vector2(-0.6f, 33.4f), 3), (new Vector2(1.7f, 34.6f), 1),
            // ケーキの段（反対側）
            (new Vector2(4.5f, 21.5f), 1), (new Vector2(4.5f, 24.1f), 1), (new Vector2(4.4f, 26.7f), 1), (new Vector2(3.3f, 29f), 1), (new Vector2(2.1f, 31.3f), 1),
            (new Vector2(-1.7f, 34.6f), 1),
            // てっぺんの振り子
            (new Vector2(-2.6f, 26.4f), 1), (new Vector2(-7f, 28.9f), 1), (new Vector2(-8.4f, 27f), 1), (new Vector2(-9f, 24.5f), 1), (new Vector2(-9.8f, 22f), 1),
            (new Vector2(-11.6f, 20.1f), 1), (new Vector2(-14f, 19.1f), 3), (new Vector2(-16.6f, 19.2f), 1), (new Vector2(-18.9f, 20.4f), 1), (new Vector2(-20.5f, 22.5f), 1),
            (new Vector2(-21f, 25.1f), 1), (new Vector2(-20.4f, 27.6f), 1), (new Vector2(-18.6f, 29.4f), 20),
            // てっぺんの振り子（反対側）
            (new Vector2(2.6f, 26.4f), 1), (new Vector2(7f, 28.9f), 1), (new Vector2(8.4f, 27f), 1), (new Vector2(9f, 24.5f), 1), (new Vector2(9.8f, 22f), 1),
            (new Vector2(11.6f, 20.1f), 1), (new Vector2(14f, 19.1f), 3), (new Vector2(16.6f, 19.2f), 1), (new Vector2(18.9f, 20.4f), 1), (new Vector2(20.5f, 22.5f), 1),
            (new Vector2(21f, 25.1f), 1), (new Vector2(20.4f, 27.6f), 1), (new Vector2(18.6f, 29.4f), 20),
            // 上の拠点の振り子
            (new Vector2(-35.9f, 19.8f), 1), (new Vector2(-33.4f, 20.4f), 1), (new Vector2(-30.9f, 19.3f), 1), (new Vector2(-28.3f, 18.8f), 3), (new Vector2(-25.7f, 19.1f), 1),
            (new Vector2(-23.3f, 20.3f), 1), (new Vector2(-20.4f, 29.7f), 1),
            // 上の拠点の振り子（反対側）
            (new Vector2(35.9f, 19.8f), 1), (new Vector2(33.4f, 20.4f), 1), (new Vector2(30.9f, 19.3f), 1), (new Vector2(28.3f, 18.8f), 3), (new Vector2(25.7f, 19.1f), 1),
            (new Vector2(23.3f, 20.3f), 1), (new Vector2(20.4f, 29.7f), 1),
            // 天の橋
            (new Vector2(-30f, 36.5f), 1), (new Vector2(-26.3f, 37.5f), 1), (new Vector2(-22.6f, 38.5f), 1), (new Vector2(-18.9f, 39.4f), 20), (new Vector2(-15.2f, 40.1f), 1),
            (new Vector2(-11.4f, 40.7f), 1), (new Vector2(-7.6f, 41.1f), 1), (new Vector2(-3.8f, 41.4f), 1), (new Vector2(0f, 41.6f), 20),
            // 天の橋（反対側）
            (new Vector2(30f, 36.5f), 1), (new Vector2(26.3f, 37.5f), 1), (new Vector2(22.6f, 38.5f), 1), (new Vector2(18.9f, 39.4f), 20), (new Vector2(15.2f, 40.1f), 1),
            (new Vector2(11.4f, 40.7f), 1), (new Vector2(7.6f, 41.1f), 1), (new Vector2(3.8f, 41.4f), 1),
            // トースター
            (new Vector2(-35.5f, 6.5f), 1), (new Vector2(-35.5f, 9.5f), 1), (new Vector2(-35.5f, 12.4f), 1), (new Vector2(-35.5f, 15.4f), 1), (new Vector2(-36.5f, 18f), 20),
            (new Vector2(-39f, 18.5f), 1),
            // やかんの湯気
            (new Vector2(30.2f, 10.7f), 1), (new Vector2(30.2f, 13.3f), 1), (new Vector2(31.4f, 15.6f), 20), (new Vector2(33.3f, 17.2f), 1), (new Vector2(35.7f, 17.8f), 1),
            (new Vector2(38.2f, 17f), 1),
            // シンクの排水溝
            (new Vector2(35f, 1f), 1), (new Vector2(36.2f, -1.4f), 1), (new Vector2(37.9f, -3f), 3), (new Vector2(40.5f, -2.4f), 1), (new Vector2(42.8f, -1.2f), 1),
            (new Vector2(45.6f, -1.2f), 1), (new Vector2(47.9f, -0.8f), 1), (new Vector2(47.9f, 1.9f), 1), (new Vector2(47.9f, 4.6f), 1), (new Vector2(47.9f, 7.3f), 20),
            (new Vector2(47.9f, 10f), 1), (new Vector2(47.9f, 12.7f), 1), (new Vector2(47.9f, 15.4f), 1), (new Vector2(45.4f, 16f), 1), (new Vector2(40f, 15.5f), 1),
        };

        public static readonly (Vector2, int)[] Lab =
        {
            // 実験室の床
            (new Vector2(-40f, 0.9f), 1), (new Vector2(-37.2f, 0.9f), 20), (new Vector2(-34.5f, 0.9f), 1), (new Vector2(-31.7f, 0.9f), 20), (new Vector2(-28.9f, 0.9f), 1),
            // 実験室の床（反対側）
            (new Vector2(40f, 0.9f), 1), (new Vector2(37.2f, 0.9f), 20), (new Vector2(34.5f, 0.9f), 1), (new Vector2(31.7f, 0.9f), 20), (new Vector2(28.9f, 0.9f), 1),
            // 気送管
            (new Vector2(-43.6f, 0.9f), 1), (new Vector2(-46.4f, 1.2f), 1), (new Vector2(-48.3f, 3.2f), 1), (new Vector2(-48.6f, 6f), 1), (new Vector2(-48.6f, 8.8f), 3),
            (new Vector2(-48.6f, 11.6f), 1), (new Vector2(-48.6f, 14.4f), 1), (new Vector2(-48.6f, 17.2f), 1), (new Vector2(-48.6f, 20f), 20), (new Vector2(-48.6f, 22.9f), 1),
            (new Vector2(-48.6f, 25.7f), 1), (new Vector2(-48.6f, 28.5f), 1), (new Vector2(-48.6f, 31.3f), 1), (new Vector2(-47.9f, 33.9f), 1), (new Vector2(-45.2f, 34.5f), 1),
            (new Vector2(-41.1f, 30.9f), 1),
            // 気送管（反対側）
            (new Vector2(43.6f, 0.9f), 1), (new Vector2(46.4f, 1.2f), 1), (new Vector2(48.3f, 3.2f), 1), (new Vector2(48.6f, 6f), 1), (new Vector2(48.6f, 8.8f), 3),
            (new Vector2(48.6f, 11.6f), 1), (new Vector2(48.6f, 14.4f), 1), (new Vector2(48.6f, 17.2f), 1), (new Vector2(48.6f, 20f), 20), (new Vector2(48.6f, 22.9f), 1),
            (new Vector2(48.6f, 25.7f), 1), (new Vector2(48.6f, 28.5f), 1), (new Vector2(48.6f, 31.3f), 1), (new Vector2(47.9f, 33.9f), 1), (new Vector2(45.2f, 34.5f), 1),
            (new Vector2(41.1f, 30.9f), 1),
            // 左上の床から二つの振り子
            (new Vector2(-37.9f, 30.9f), 1), (new Vector2(-35.5f, 30.2f), 1), (new Vector2(-33.7f, 28.4f), 1), (new Vector2(-32.2f, 26.2f), 1), (new Vector2(-31.1f, 23.9f), 1),
            (new Vector2(-29.9f, 21.7f), 1), (new Vector2(-28f, 19.9f), 1), (new Vector2(-25.6f, 18.9f), 1), (new Vector2(-23.1f, 18.8f), 3), (new Vector2(-20.6f, 19.5f), 1),
            (new Vector2(-18.3f, 20.8f), 1), (new Vector2(-17f, 22.5f), 20),
            // 左上の床から二つの振り子（反対側）
            (new Vector2(37.9f, 30.9f), 1), (new Vector2(35.5f, 30.2f), 1), (new Vector2(33.7f, 28.4f), 1), (new Vector2(32.2f, 26.2f), 1), (new Vector2(31.1f, 23.9f), 1),
            (new Vector2(29.9f, 21.7f), 1), (new Vector2(28f, 19.9f), 1), (new Vector2(25.6f, 18.9f), 1), (new Vector2(23.1f, 18.8f), 3), (new Vector2(20.6f, 19.5f), 1),
            (new Vector2(18.3f, 20.8f), 1), (new Vector2(17f, 22.5f), 20),
            // 実験室の屋根から棚へ
            (new Vector2(-36f, 8.5f), 1), (new Vector2(-34.2f, 10.3f), 1), (new Vector2(-31.9f, 11.1f), 1), (new Vector2(-30.2f, 12.9f), 1), (new Vector2(-28.3f, 14.5f), 1),
            (new Vector2(-27f, 16.6f), 1), (new Vector2(-28.6f, 17.5f), 1),
            // 実験室の屋根から棚へ（反対側）
            (new Vector2(36f, 8.5f), 1), (new Vector2(34.2f, 10.3f), 1), (new Vector2(31.9f, 11.1f), 1), (new Vector2(30.2f, 12.9f), 1), (new Vector2(28.3f, 14.5f), 1),
            (new Vector2(27f, 16.6f), 1), (new Vector2(28.6f, 17.5f), 1),
            // 棚から輪へ
            (new Vector2(-24.5f, 20f), 1), (new Vector2(-19.4f, 18.5f), 1), (new Vector2(-17.1f, 17.4f), 1), (new Vector2(-14.7f, 16.2f), 3), (new Vector2(-12.1f, 16.1f), 1),
            (new Vector2(-9.5f, 15.7f), 1), (new Vector2(-7.1f, 15.1f), 1), (new Vector2(-5.4f, 15.4f), 1), (new Vector2(-4.5f, 13.5f), 1), (new Vector2(-3.9f, 10.9f), 1),
            // 棚から輪へ（反対側）
            (new Vector2(24.5f, 20f), 1), (new Vector2(19.4f, 18.5f), 1), (new Vector2(17.1f, 17.4f), 1), (new Vector2(14.7f, 16.2f), 3), (new Vector2(12.1f, 16.1f), 1),
            (new Vector2(9.5f, 15.7f), 1), (new Vector2(7.1f, 15.1f), 1), (new Vector2(5.4f, 15.4f), 1), (new Vector2(4.5f, 13.5f), 1), (new Vector2(3.9f, 10.9f), 1),
            // コンベアから頂上へ
            (new Vector2(-5.4f, 25f), 1), (new Vector2(-4.7f, 27.8f), 1), (new Vector2(-4.2f, 30.7f), 1), (new Vector2(-4.4f, 33.6f), 1),
            // コンベアから頂上へ（反対側）
            (new Vector2(5.4f, 25f), 1), (new Vector2(4.7f, 27.8f), 1), (new Vector2(4.2f, 30.7f), 1), (new Vector2(4.4f, 33.6f), 1),
            // 頂上から左上へ
            (new Vector2(-2.6f, 34.4f), 1), (new Vector2(-4.5f, 36.3f), 1), (new Vector2(-7.1f, 36.8f), 1), (new Vector2(-9.4f, 35.5f), 1), (new Vector2(-11.1f, 33.4f), 1),
            (new Vector2(-12.4f, 31f), 1), (new Vector2(-14.1f, 29f), 1), (new Vector2(-16.6f, 27.8f), 1), (new Vector2(-19.3f, 27.8f), 3), (new Vector2(-21.7f, 28.8f), 1),
            (new Vector2(-23.5f, 30.8f), 1), (new Vector2(-24.3f, 33.4f), 20), (new Vector2(-24f, 36.1f), 1), (new Vector2(-22.5f, 38.2f), 1),
            // 頂上から左上へ（反対側）
            (new Vector2(2.6f, 34.4f), 1), (new Vector2(4.5f, 36.3f), 1), (new Vector2(7.1f, 36.8f), 1), (new Vector2(9.4f, 35.5f), 1), (new Vector2(11.1f, 33.4f), 1),
            (new Vector2(12.4f, 31f), 1), (new Vector2(14.1f, 29f), 1), (new Vector2(16.6f, 27.8f), 1), (new Vector2(19.3f, 27.8f), 3), (new Vector2(21.7f, 28.8f), 1),
            (new Vector2(23.5f, 30.8f), 1), (new Vector2(24.3f, 33.4f), 20), (new Vector2(24f, 36.1f), 1), (new Vector2(22.5f, 38.2f), 1),
            // 中央の昇降機
            (new Vector2(0f, 3.5f), 1), (new Vector2(0f, 6.3f), 1), (new Vector2(0f, 9.1f), 1), (new Vector2(0f, 11.9f), 3), (new Vector2(0f, 14.7f), 1),
            (new Vector2(0f, 17.5f), 1), (new Vector2(0f, 20.3f), 20),
            // 頂上のアンカー
            (new Vector2(0f, 34.4f), 1), (new Vector2(0f, 36.9f), 1), (new Vector2(0f, 39.5f), 1), (new Vector2(0f, 42f), 1), (new Vector2(0f, 44.5f), 20),
            // 台から床へ
            (new Vector2(-18.7f, 7.4f), 1), (new Vector2(-21.2f, 6.9f), 1), (new Vector2(-23.1f, 5.2f), 1), (new Vector2(-24.5f, 3.2f), 1), (new Vector2(-25.6f, 0.9f), 1),
            // 台のジャンプ台からコンベアへ
            (new Vector2(-14.1f, 10f), 1), (new Vector2(-11.4f, 14.8f), 1), (new Vector2(-6.6f, 16.5f), 1), (new Vector2(-2.6f, 15.6f), 1), (new Vector2(-2f, 23f), 1),
            (new Vector2(-4.7f, 23.5f), 1),
        };

        public static readonly (Vector2, int)[] Manor =
        {
            // 前庭のジャンプ台（左）
            (new Vector2(-10.8f, 5.1f), 1), (new Vector2(-9.8f, 7.6f), 1), (new Vector2(-8.5f, 9.9f), 1), (new Vector2(-7.4f, 11f), 1), (new Vector2(-5.6f, 11.5f), 1),
            // 前庭のジャンプ台（右）
            (new Vector2(10.8f, 5.1f), 1), (new Vector2(9.8f, 7.6f), 1), (new Vector2(8.5f, 9.9f), 1), (new Vector2(7.4f, 11f), 1), (new Vector2(5.6f, 11.5f), 1),
            // バルコニーから屋根へ（左）
            (new Vector2(-10.9f, 13.9f), 1), (new Vector2(-13.1f, 12.5f), 1), (new Vector2(-15.6f, 11.4f), 3), (new Vector2(-18.2f, 11.4f), 1), (new Vector2(-20.7f, 12.4f), 1),
            (new Vector2(-22.6f, 14.3f), 1), (new Vector2(-23.6f, 16.8f), 1), (new Vector2(-24f, 19.4f), 1), (new Vector2(-24.7f, 22f), 20),
            // バルコニーから屋根へ（右）
            (new Vector2(10.9f, 13.9f), 1), (new Vector2(13.1f, 12.5f), 1), (new Vector2(15.6f, 11.4f), 3), (new Vector2(18.2f, 11.4f), 1), (new Vector2(20.7f, 12.4f), 1),
            (new Vector2(22.6f, 14.3f), 1), (new Vector2(23.6f, 16.8f), 1), (new Vector2(24f, 19.4f), 1), (new Vector2(24.7f, 22f), 20),
            // 塔をのぼる（左）
            (new Vector2(-2.9f, 22.5f), 1), (new Vector2(-2.9f, 25.3f), 1), (new Vector2(-2.9f, 28.2f), 1), (new Vector2(-2.9f, 31f), 20),
            // 塔をのぼる（右）
            (new Vector2(2.9f, 22.5f), 1), (new Vector2(2.9f, 25.3f), 1), (new Vector2(2.9f, 28.2f), 1), (new Vector2(2.9f, 31f), 20),
            // 塔から空へ（左）
            (new Vector2(-2.6f, 33.5f), 1), (new Vector2(-4.5f, 35.4f), 1), (new Vector2(-7f, 35.9f), 1), (new Vector2(-9.3f, 34.6f), 1), (new Vector2(-11f, 32.5f), 1),
            (new Vector2(-12.4f, 30.2f), 1), (new Vector2(-13.5f, 27.8f), 1), (new Vector2(-15.8f, 27f), 1), (new Vector2(-18.3f, 26.1f), 1), (new Vector2(-20.5f, 24.6f), 1),
            (new Vector2(-22.8f, 23.3f), 3), (new Vector2(-25.5f, 23.4f), 1), (new Vector2(-27.7f, 24.8f), 1), (new Vector2(-28.8f, 27.2f), 1), (new Vector2(-28.5f, 29.8f), 20),
            (new Vector2(-26.8f, 31.7f), 1),
            // 塔から空へ（右）
            (new Vector2(2.6f, 33.5f), 1), (new Vector2(4.4f, 35.3f), 1), (new Vector2(6.9f, 36f), 1), (new Vector2(9.2f, 34.7f), 1), (new Vector2(10.9f, 32.7f), 1),
            (new Vector2(12.2f, 30.5f), 1), (new Vector2(13.4f, 28.1f), 1), (new Vector2(14.4f, 25.7f), 1), (new Vector2(15.5f, 23.3f), 1), (new Vector2(17f, 21.2f), 1),
            (new Vector2(19.1f, 19.6f), 3), (new Vector2(21.5f, 18.6f), 1), (new Vector2(26.7f, 18.7f), 1), (new Vector2(29.1f, 19.7f), 20),
            // 塔のてっぺん
            (new Vector2(0f, 33.5f), 1), (new Vector2(0f, 36f), 1), (new Vector2(0f, 41.1f), 20),
            // 前庭から墓場へ
            (new Vector2(-13.8f, 2.9f), 1), (new Vector2(-15.6f, 4.7f), 1), (new Vector2(-18f, 5.7f), 1), (new Vector2(-20f, 7.5f), 1), (new Vector2(-22.5f, 7.8f), 3),
            (new Vector2(-24.7f, 6.3f), 1), (new Vector2(-26f, 4f), 1), (new Vector2(-26.1f, 1.4f), 1),
            // 前庭から農園へ
            (new Vector2(13.8f, 2.9f), 1), (new Vector2(15.6f, 4.7f), 1), (new Vector2(18f, 5.7f), 1), (new Vector2(20f, 7.5f), 1), (new Vector2(22.5f, 7.8f), 3),
            (new Vector2(24.7f, 6.3f), 1), (new Vector2(26f, 4f), 1), (new Vector2(26.1f, 1.4f), 1),
            // 納骨堂のジャンプ台
            (new Vector2(-31.5f, 8.4f), 1), (new Vector2(-30.3f, 10.7f), 1), (new Vector2(-26.9f, 14.3f), 20), (new Vector2(-25.2f, 14f), 1), (new Vector2(-27.2f, 12.4f), 1),
            (new Vector2(-32.2f, 12.1f), 1), (new Vector2(-34.3f, 13.4f), 1),
            // 納骨堂の中
            (new Vector2(-31f, 0.8f), 1), (new Vector2(-31f, 3.6f), 20),
            // 地下の洞窟
            (new Vector2(-34.1f, -4.5f), 1), (new Vector2(-37.1f, -4.5f), 1), (new Vector2(-40.1f, -4.5f), 3), (new Vector2(-43.1f, -4.5f), 1), (new Vector2(-46.2f, -4.5f), 20),
            // 地下の洞窟（右）
            (new Vector2(-29.9f, -4.5f), 1), (new Vector2(-27.3f, -4.5f), 1), (new Vector2(-24.7f, -4.5f), 3),
            // 墓場の左
            (new Vector2(-37.4f, 0.9f), 1), (new Vector2(-38.1f, 3.4f), 1), (new Vector2(-39.9f, 5.1f), 1), (new Vector2(-42.6f, 5.2f), 1), (new Vector2(-44.2f, 3f), 1),
            // 枯れ木の枝
            (new Vector2(-41f, 13.4f), 1), (new Vector2(-39.3f, 15.1f), 1), (new Vector2(-37.1f, 15.9f), 3), (new Vector2(-34.9f, 15.1f), 1),
            // カカシを渡る
            (new Vector2(29.3f, 5.9f), 1), (new Vector2(30.3f, 8.3f), 1), (new Vector2(32.6f, 7.6f), 1), (new Vector2(35f, 8.4f), 20), (new Vector2(39.2f, 7.4f), 1),
            (new Vector2(40.8f, 8.4f), 3), (new Vector2(42.8f, 7.1f), 1), (new Vector2(44.2f, 5.8f), 1), (new Vector2(45.7f, 3.9f), 1), (new Vector2(45.5f, 1.2f), 1),
            // 鐘楼の足場
            (new Vector2(42.4f, 13.5f), 1), (new Vector2(40.5f, 15.3f), 1), (new Vector2(38.1f, 16f), 3), (new Vector2(35.8f, 14.8f), 1), (new Vector2(34.1f, 12.8f), 1),
            (new Vector2(32.8f, 10.5f), 1),
            // 昇降台
            (new Vector2(51.6f, 8f), 3), (new Vector2(51.6f, 22f), 20),
        };

        public static readonly (Vector2, int)[] SnowSea =
        {
            // 中央の柱
            (new Vector2(0f, 11.6f), 1), (new Vector2(0f, 14.6f), 3), (new Vector2(0f, 17.6f), 1),
            // 左の流氷へ
            (new Vector2(-4.6f, 1.9f), 1), (new Vector2(-6.4f, 3.7f), 1), (new Vector2(-8.9f, 4.4f), 3), (new Vector2(-11.2f, 5.4f), 1), (new Vector2(-12.7f, 7.5f), 1),
            (new Vector2(-14.5f, 9.4f), 1), (new Vector2(-16.1f, 9.5f), 1), (new Vector2(-16f, 4.3f), 1), (new Vector2(-16f, 1.7f), 1),
            // 雪原へ上がる
            (new Vector2(-19f, 3.3f), 1), (new Vector2(-21.6f, 3.8f), 1), (new Vector2(-23.6f, 4.5f), 1), (new Vector2(-23.6f, 7.3f), 3), (new Vector2(-25.6f, 12.3f), 1),
            (new Vector2(-28.2f, 12.9f), 1), (new Vector2(-32.2f, 9.2f), 1), (new Vector2(-33.6f, 6.9f), 1),
            // 雪原のジャンプ台から丘へ
            (new Vector2(-34.7f, 9.5f), 1), (new Vector2(-35.9f, 11.8f), 1), (new Vector2(-37.4f, 14f), 1), (new Vector2(-39.3f, 15.7f), 3), (new Vector2(-44f, 14.9f), 1),
            (new Vector2(-45.7f, 12.9f), 20),
            // 丘の発射台
            (new Vector2(-39.8f, 13f), 1), (new Vector2(-34.7f, 14.2f), 1), (new Vector2(-32.1f, 14f), 3), (new Vector2(-29.6f, 13.3f), 1), (new Vector2(-25.1f, 10.7f), 20),
            (new Vector2(-23.2f, 9f), 1), (new Vector2(-21.3f, 7.1f), 1), (new Vector2(-19.5f, 5.2f), 1),
            // 海食洞
            (new Vector2(-23.3f, 2f), 1), (new Vector2(-24.8f, -0.2f), 1), (new Vector2(-26.6f, -2.1f), 1), (new Vector2(-29.4f, -2.1f), 20), (new Vector2(-32.1f, -2.1f), 3),
            (new Vector2(-37.6f, -2.1f), 3), (new Vector2(-40.4f, -2.1f), 1), (new Vector2(-43.1f, -2.1f), 1), (new Vector2(-45.9f, -2.1f), 20),
            // 上の足場の振り子
            (new Vector2(-13f, 15.5f), 1), (new Vector2(-14.6f, 17.7f), 1), (new Vector2(-17.3f, 17.6f), 1), (new Vector2(-20f, 16.8f), 3), (new Vector2(-22.7f, 17.6f), 1),
            (new Vector2(-24.6f, 19.7f), 1), (new Vector2(-25.1f, 22.5f), 20), (new Vector2(-24f, 25f), 1),
            // 上の足場からてっぺんへ
            (new Vector2(-11.5f, 17.7f), 1), (new Vector2(-8.8f, 17.7f), 1), (new Vector2(-6.5f, 16.3f), 1), (new Vector2(-3.8f, 15.6f), 1), (new Vector2(-1.2f, 16f), 3),
            (new Vector2(3.1f, 19.4f), 1), (new Vector2(4.4f, 21.9f), 1), (new Vector2(4.4f, 24.5f), 1),
            // てっぺんの渡り
            (new Vector2(-3f, 25.5f), 1), (new Vector2(-1.7f, 27.2f), 1), (new Vector2(0.7f, 26.3f), 1), (new Vector2(3.1f, 25.5f), 1), (new Vector2(5.6f, 25.4f), 1),
            (new Vector2(8.1f, 24.7f), 20),
            // 右の流氷の崖へ
            (new Vector2(4.6f, 1.9f), 1), (new Vector2(6.7f, 3.9f), 1), (new Vector2(9.4f, 4.4f), 1), (new Vector2(11.6f, 6.1f), 1), (new Vector2(11.6f, 9f), 1),
            (new Vector2(11.6f, 11.9f), 3), (new Vector2(11.1f, 14.5f), 1),
            // 崖のジャンプ台
            (new Vector2(15.7f, 15.2f), 1), (new Vector2(17.1f, 17.6f), 1), (new Vector2(19f, 19.7f), 1), (new Vector2(21.5f, 20.7f), 3), (new Vector2(23.7f, 22.3f), 1),
            (new Vector2(24.6f, 24.9f), 1), (new Vector2(25.7f, 27.4f), 20),
            // 右の足場から帆柱へ
            (new Vector2(27f, 17.5f), 1), (new Vector2(28.3f, 19.6f), 1), (new Vector2(30.8f, 19.8f), 1), (new Vector2(33f, 18.5f), 3), (new Vector2(35.5f, 18.6f), 1),
            (new Vector2(37.5f, 20.2f), 1), (new Vector2(39.6f, 21.7f), 1), (new Vector2(41.9f, 22.8f), 1), (new Vector2(41.9f, 20.4f), 1), (new Vector2(41.9f, 17.8f), 20),
            // 船への橋
            (new Vector2(19f, 12.9f), 1), (new Vector2(21.6f, 12.6f), 1), (new Vector2(23.7f, 11.1f), 1), (new Vector2(25.2f, 9f), 3), (new Vector2(26.5f, 6.7f), 1),
            (new Vector2(27.6f, 4.3f), 1), (new Vector2(29.3f, 2.9f), 1), (new Vector2(31.8f, 3.1f), 1), (new Vector2(33.8f, 4.9f), 1), (new Vector2(36.3f, 5.3f), 1),
            (new Vector2(38.3f, 4.7f), 1), (new Vector2(39.4f, 7.1f), 1), (new Vector2(40.6f, 9.4f), 1), (new Vector2(41.3f, 11.8f), 1), (new Vector2(41.3f, 6.5f), 1),
            (new Vector2(41.3f, 3.9f), 1),
            // 船倉
            (new Vector2(34.3f, 2.3f), 1), (new Vector2(36.2f, 0.5f), 1), (new Vector2(38.2f, -0.6f), 3), (new Vector2(40.8f, -0.6f), 1), (new Vector2(43.4f, -0.6f), 1),
            (new Vector2(45.9f, -0.6f), 20),
            // 船尾から外へ
            (new Vector2(45f, 3.9f), 1), (new Vector2(46.4f, 6.1f), 1), (new Vector2(49.1f, 6.2f), 1), (new Vector2(51.2f, 4.8f), 1), (new Vector2(52.1f, 7.1f), 20),
            (new Vector2(47.8f, 4.1f), 1), (new Vector2(47.4f, 1.4f), 1),
            // 海面すれすれの振り子（右）
            (new Vector2(7.6f, 1.1f), 1), (new Vector2(9.4f, -0.7f), 1), (new Vector2(10.8f, -2.9f), 20),
            // 海面すれすれの振り子（左）
            (new Vector2(-10.8f, 1.4f), 1), (new Vector2(-8.4f, 0.7f), 1), (new Vector2(-6.7f, -1.1f), 20), (new Vector2(-5.4f, -3.3f), 1),
        };

        public static readonly (Vector2, int)[] SpaceStation =
        {
            // 発射台で隣の島へ
            (new Vector2(-6.8f, 1.8f), 1), (new Vector2(-8.7f, 3.7f), 1), (new Vector2(-10.8f, 5.4f), 1), (new Vector2(-13.2f, 6.5f), 1), (new Vector2(-15.8f, 6.7f), 3),
            (new Vector2(-18.4f, 5.9f), 1),
            // 発射台で隣の島へ（反対側）
            (new Vector2(6.8f, 1.8f), 1), (new Vector2(8.7f, 3.7f), 1), (new Vector2(10.8f, 5.4f), 1), (new Vector2(13.2f, 6.5f), 1), (new Vector2(15.8f, 6.7f), 3),
            (new Vector2(18.4f, 5.9f), 1),
            // 島のジャンプ台から上の甲板へ
            (new Vector2(-24.3f, 8.2f), 1), (new Vector2(-22.9f, 10.6f), 1), (new Vector2(-21.1f, 12.7f), 1), (new Vector2(-18.6f, 13.7f), 3), (new Vector2(-16.4f, 15.3f), 1),
            (new Vector2(-15.4f, 17.9f), 1), (new Vector2(-14.5f, 20.4f), 3),
            // 島のジャンプ台から上の甲板へ（反対側）
            (new Vector2(24.3f, 8.2f), 1), (new Vector2(22.9f, 10.6f), 1), (new Vector2(21.1f, 12.7f), 1), (new Vector2(18.6f, 13.7f), 3), (new Vector2(16.4f, 15.3f), 1),
            (new Vector2(15.4f, 17.9f), 1), (new Vector2(14.5f, 20.4f), 3),
            // 宇宙船をくぐり抜ける
            (new Vector2(-13f, 23.5f), 1), (new Vector2(-14.5f, 25.7f), 1), (new Vector2(-16.8f, 27f), 1), (new Vector2(-19.1f, 28.4f), 1), (new Vector2(-21.3f, 27.4f), 3),
            (new Vector2(-23.9f, 26.4f), 1), (new Vector2(-26.5f, 25.4f), 1), (new Vector2(-29.2f, 24.9f), 1), (new Vector2(-32f, 24.9f), 3), (new Vector2(-34.8f, 24.9f), 1),
            (new Vector2(-37.6f, 24.9f), 1), (new Vector2(-40.2f, 25.7f), 20), (new Vector2(-42.7f, 24.7f), 1), (new Vector2(-43.5f, 22.1f), 1), (new Vector2(-43f, 19.4f), 1),
            (new Vector2(-42f, 16.8f), 1), (new Vector2(-41.2f, 14.1f), 1),
            // 宇宙船をくぐり抜ける（反対側）
            (new Vector2(13f, 23.5f), 1), (new Vector2(14.5f, 25.7f), 1), (new Vector2(16.8f, 27f), 1), (new Vector2(19.1f, 28.4f), 1), (new Vector2(21.3f, 27.4f), 3),
            (new Vector2(23.9f, 26.4f), 1), (new Vector2(26.5f, 25.4f), 1), (new Vector2(29.2f, 24.9f), 1), (new Vector2(32f, 24.9f), 3), (new Vector2(34.8f, 24.9f), 1),
            (new Vector2(37.6f, 24.9f), 1), (new Vector2(40.2f, 25.7f), 20), (new Vector2(42.7f, 24.7f), 1), (new Vector2(43.5f, 22.1f), 1), (new Vector2(43f, 19.4f), 1),
            (new Vector2(42f, 16.8f), 1), (new Vector2(41.2f, 14.1f), 1),
            // 外の島の裏
            (new Vector2(-29f, 6f), 1), (new Vector2(-30.4f, 8.1f), 1), (new Vector2(-32.9f, 8.2f), 1), (new Vector2(-34.9f, 6.4f), 1), (new Vector2(-37.5f, 5.9f), 20),
            (new Vector2(-39.9f, 7f), 1), (new Vector2(-41.1f, 9f), 1),
            // 外の島の裏（反対側）
            (new Vector2(29f, 6f), 1), (new Vector2(30.4f, 8.1f), 1), (new Vector2(32.9f, 8.2f), 1), (new Vector2(34.9f, 6.4f), 1), (new Vector2(37.5f, 5.9f), 20),
            (new Vector2(39.9f, 7f), 1), (new Vector2(41.1f, 9f), 1),
            // 外の島からコイルガンへ
            (new Vector2(-40.2f, 16.5f), 1), (new Vector2(-37.8f, 18.7f), 1), (new Vector2(-34.8f, 18.4f), 1), (new Vector2(-31.6f, 18.4f), 1), (new Vector2(-28.3f, 18.8f), 1),
            (new Vector2(-25f, 19f), 3), (new Vector2(-21.8f, 18.9f), 1), (new Vector2(-18.5f, 18.7f), 1), (new Vector2(-8.8f, 16.7f), 1), (new Vector2(-5.7f, 15.7f), 1),
            (new Vector2(-2.6f, 14.5f), 1),
            // 外の島からコイルガンへ（反対側）
            (new Vector2(40.2f, 16.5f), 1), (new Vector2(37.8f, 18.7f), 1), (new Vector2(34.8f, 18.4f), 1), (new Vector2(31.6f, 18.4f), 1), (new Vector2(28.3f, 18.8f), 1),
            (new Vector2(25f, 19f), 3), (new Vector2(21.8f, 18.9f), 1), (new Vector2(18.5f, 18.7f), 1), (new Vector2(8.8f, 16.7f), 1), (new Vector2(5.7f, 15.7f), 1),
            (new Vector2(2.6f, 14.5f), 1),
            // 土台の裏
            (new Vector2(-11f, -6f), 1), (new Vector2(-9.1f, -7.7f), 1), (new Vector2(-7.2f, -9.5f), 1), (new Vector2(-4.8f, -10.3f), 3), (new Vector2(-2.2f, -10f), 1),
            (new Vector2(0f, -8.8f), 20),
            // 土台の裏（反対側）
            (new Vector2(11f, -6f), 1), (new Vector2(9.1f, -7.7f), 1), (new Vector2(7.2f, -9.5f), 1), (new Vector2(4.8f, -10.3f), 3), (new Vector2(2.2f, -10f), 1),
            // 中央の柱
            (new Vector2(0f, 2.4f), 1), (new Vector2(0f, 5.2f), 1),
            // 上の甲板の振り子
            (new Vector2(-8f, 23.5f), 1), (new Vector2(-6.6f, 25.6f), 1), (new Vector2(-4f, 25.8f), 3), (new Vector2(-1.5f, 24.8f), 1), (new Vector2(1.2f, 24.6f), 1),
            (new Vector2(3.9f, 24.3f), 3), (new Vector2(6.5f, 23.5f), 1),
            // 甲板から真上へ
            (new Vector2(0f, 23.5f), 1), (new Vector2(0f, 26f), 1), (new Vector2(0f, 28.6f), 1), (new Vector2(0f, 31.1f), 1), (new Vector2(0f, 33.6f), 20),
            // 隣の島から中央へ
            (new Vector2(-13.7f, 8.2f), 1), (new Vector2(-9.6f, 10f), 1), (new Vector2(-11.1f, 12.2f), 1), (new Vector2(-13.6f, 11.7f), 1), (new Vector2(-12f, 7.7f), 3),
            (new Vector2(-11.8f, 10.5f), 1), (new Vector2(-9.1f, 8f), 1), (new Vector2(-7.4f, 5.8f), 1), (new Vector2(-6f, 3.4f), 1), (new Vector2(-4.8f, 0.9f), 1),
        };

        public static readonly (Vector2, int)[] Stadium =
        {
            // 棒高跳び（内）
            (new Vector2(-21f, 7.8f), 1), (new Vector2(-17.6f, 12f), 1), (new Vector2(-14.9f, 12.6f), 3), (new Vector2(-12.6f, 11.2f), 1), (new Vector2(-10.2f, 9.9f), 1),
            (new Vector2(-7.6f, 9.1f), 1), (new Vector2(-4.9f, 9.1f), 1), (new Vector2(-2.2f, 9.7f), 1), (new Vector2(2.3f, 12.7f), 1), (new Vector2(3.8f, 15f), 1),
            (new Vector2(4.7f, 17.6f), 1), (new Vector2(5f, 20.3f), 1),
            // 棒高跳び（内）（反対側）
            (new Vector2(21f, 7.8f), 1), (new Vector2(17.6f, 12f), 1), (new Vector2(14.9f, 12.6f), 3), (new Vector2(12.6f, 11.2f), 1), (new Vector2(10.2f, 9.9f), 1),
            (new Vector2(7.6f, 9.1f), 1), (new Vector2(4.9f, 9.1f), 1), (new Vector2(2.2f, 9.7f), 1), (new Vector2(-2.3f, 12.7f), 1), (new Vector2(-3.8f, 15f), 1),
            (new Vector2(-4.7f, 17.6f), 1), (new Vector2(-5f, 20.3f), 1),
            // 斜めの踏切台
            (new Vector2(-25.2f, 3f), 3), (new Vector2(-22.6f, 3f), 1), (new Vector2(-20f, 2.5f), 1), (new Vector2(-18.4f, 1f), 1), (new Vector2(-17.6f, 3.3f), 1),
            (new Vector2(-15.1f, 3f), 1), (new Vector2(-13.1f, 1.3f), 1), (new Vector2(-10.6f, 0.9f), 1), (new Vector2(-8f, 0.9f), 1), (new Vector2(-5.3f, 0.9f), 1),
            (new Vector2(-4.5f, 3.3f), 1), (new Vector2(-2f, 3.9f), 1),
            // 斜めの踏切台（反対側）
            (new Vector2(25.2f, 3f), 3), (new Vector2(22.6f, 3f), 1), (new Vector2(20f, 2.5f), 1), (new Vector2(18.4f, 1f), 1), (new Vector2(17.6f, 3.3f), 1),
            (new Vector2(15.1f, 3f), 1), (new Vector2(13.1f, 1.3f), 1), (new Vector2(10.6f, 0.9f), 1), (new Vector2(8f, 0.9f), 1), (new Vector2(5.3f, 0.9f), 1),
            (new Vector2(4.5f, 3.3f), 1), (new Vector2(2f, 3.9f), 1),
            // スタンドのジャンプ台
            (new Vector2(-45.8f, 14.8f), 1), (new Vector2(-45.2f, 13f), 1), (new Vector2(-43.6f, 10.7f), 1), (new Vector2(-41.3f, 9.4f), 1), (new Vector2(-38.5f, 9.7f), 1),
            (new Vector2(-36.1f, 11.2f), 20), (new Vector2(-34.5f, 13.6f), 1),
            // スタンドのジャンプ台（反対側）
            (new Vector2(45.8f, 14.8f), 1), (new Vector2(45.2f, 13f), 1), (new Vector2(43.6f, 10.7f), 1), (new Vector2(41.3f, 9.4f), 1), (new Vector2(38.5f, 9.7f), 1),
            (new Vector2(36.1f, 11.2f), 20), (new Vector2(34.5f, 13.6f), 1),
            // 上のスタンドから照明塔へ
            (new Vector2(-41f, 17.5f), 1), (new Vector2(-38.9f, 19.5f), 1), (new Vector2(-36.1f, 19.9f), 1), (new Vector2(-36f, 22.1f), 1), (new Vector2(-36.7f, 24.9f), 3),
            (new Vector2(-37.6f, 27.6f), 1), (new Vector2(-35.8f, 29f), 1), (new Vector2(-31.6f, 25.4f), 1),
            // 上のスタンドから照明塔へ（反対側）
            (new Vector2(41f, 17.5f), 1), (new Vector2(38.9f, 19.5f), 1), (new Vector2(36.1f, 19.9f), 1), (new Vector2(36f, 22.1f), 1), (new Vector2(36.7f, 24.9f), 3),
            (new Vector2(37.6f, 27.6f), 1), (new Vector2(35.8f, 29f), 1), (new Vector2(31.6f, 25.4f), 1),
            // 照明塔から空の振り子
            (new Vector2(-28.4f, 27.3f), 1), (new Vector2(-25.7f, 27.8f), 1), (new Vector2(-23.4f, 26.3f), 1), (new Vector2(-21.7f, 24.1f), 1), (new Vector2(-20.4f, 21.6f), 1),
            (new Vector2(-18.6f, 19.9f), 3), (new Vector2(-15.8f, 20.1f), 1), (new Vector2(-13.2f, 21f), 1), (new Vector2(-10.9f, 22.5f), 20),
            // 照明塔から空の振り子（反対側）
            (new Vector2(28.4f, 27.3f), 1), (new Vector2(25.7f, 27.8f), 1), (new Vector2(23.4f, 26.3f), 1), (new Vector2(21.7f, 24.1f), 1), (new Vector2(20.4f, 21.6f), 1),
            (new Vector2(18.6f, 19.9f), 3), (new Vector2(15.8f, 20.1f), 1), (new Vector2(13.2f, 21f), 1), (new Vector2(10.9f, 22.5f), 20),
            // 外の振り子
            (new Vector2(-49f, 17.5f), 1), (new Vector2(-51f, 19.4f), 1), (new Vector2(-53.5f, 19.9f), 20),
            // 外の振り子（反対側）
            (new Vector2(49f, 17.5f), 1), (new Vector2(51f, 19.4f), 1), (new Vector2(53.5f, 19.9f), 20),
            // 得点板から高い空へ
            (new Vector2(-7.6f, 33.9f), 1), (new Vector2(-9.4f, 35.7f), 1), (new Vector2(-11.8f, 36.4f), 3), (new Vector2(-14.4f, 36.2f), 1), (new Vector2(-16.9f, 36f), 1),
            (new Vector2(-19.4f, 35.3f), 1), (new Vector2(-21.5f, 33.9f), 1), (new Vector2(-22.7f, 31.6f), 20), (new Vector2(-23.7f, 29.2f), 1),
            // 得点板から高い空へ（反対側）
            (new Vector2(7.6f, 33.9f), 1), (new Vector2(9.4f, 35.7f), 1), (new Vector2(11.8f, 36.4f), 3), (new Vector2(14.4f, 36.2f), 1), (new Vector2(16.9f, 36f), 1),
            (new Vector2(19.4f, 35.3f), 1), (new Vector2(21.5f, 33.9f), 1), (new Vector2(22.7f, 31.6f), 20), (new Vector2(23.7f, 29.2f), 1),
            // 表彰台
            (new Vector2(0f, 3.4f), 20),
            // 中央のアンカー
            (new Vector2(0f, 10f), 1), (new Vector2(0f, 12.8f), 1), (new Vector2(0f, 15.5f), 1), (new Vector2(0f, 18.2f), 20), (new Vector2(0f, 21f), 1),
            (new Vector2(0f, 23.7f), 1), (new Vector2(0f, 26.5f), 1),
            // 上昇気流
            (new Vector2(-6f, 11f), 1), (new Vector2(-6f, 13.6f), 1), (new Vector2(-6f, 16.2f), 1), (new Vector2(-6f, 18.8f), 1), (new Vector2(-6f, 23.9f), 1),
            (new Vector2(-6f, 26.5f), 1),
            // 上昇気流の向かい
            (new Vector2(6f, 13.7f), 1), (new Vector2(6f, 16.3f), 1), (new Vector2(6f, 18.8f), 1), (new Vector2(6f, 21.4f), 1), (new Vector2(6f, 23.9f), 1),
            (new Vector2(6f, 26.5f), 1),
        };

        public static readonly (Vector2, int)[] Volcano =
        {
            // 溶岩湖を渡る振り子
            (new Vector2(-5.1f, 0.9f), 1), (new Vector2(-7f, 2.8f), 1), (new Vector2(-9.6f, 3.3f), 1), (new Vector2(-12.1f, 2.3f), 3), (new Vector2(-14.8f, 2.6f), 1),
            (new Vector2(-16.9f, 4.2f), 1), (new Vector2(-18.3f, 6.6f), 1), (new Vector2(-20f, 8.6f), 3), (new Vector2(-21.5f, 9.1f), 1), (new Vector2(-21.4f, 6.4f), 1),
            // 溶岩湖を渡る振り子（反対側）
            (new Vector2(5.1f, 0.9f), 1), (new Vector2(7f, 2.8f), 1), (new Vector2(9.6f, 3.3f), 1), (new Vector2(12.1f, 2.3f), 3), (new Vector2(14.8f, 2.6f), 1),
            (new Vector2(16.9f, 4.2f), 1), (new Vector2(18.3f, 6.6f), 1), (new Vector2(20f, 8.6f), 3), (new Vector2(21.5f, 9.1f), 1), (new Vector2(21.4f, 6.4f), 1),
            // 中洲のジャンプ台から輪へ
            (new Vector2(-22.7f, 11.8f), 1), (new Vector2(-24.4f, 13.9f), 3), (new Vector2(-26.7f, 15.2f), 1), (new Vector2(-29.5f, 15f), 1), (new Vector2(-32.1f, 14.2f), 1),
            (new Vector2(-34.5f, 13f), 1), (new Vector2(-37.7f, 17f), 1), (new Vector2(-42f, 20f), 1), (new Vector2(-44.5f, 18.9f), 1), (new Vector2(-46.3f, 16.9f), 1),
            // 中洲のジャンプ台から輪へ（反対側）
            (new Vector2(22.7f, 11.8f), 1), (new Vector2(24.4f, 13.9f), 3), (new Vector2(26.7f, 15.2f), 1), (new Vector2(29.5f, 15f), 1), (new Vector2(32.1f, 14.2f), 1),
            (new Vector2(34.5f, 13f), 1), (new Vector2(37.7f, 17f), 1), (new Vector2(42f, 20f), 1), (new Vector2(44.5f, 18.9f), 1), (new Vector2(46.3f, 16.9f), 1),
            // 湯気の柱
            (new Vector2(-37.1f, 3.5f), 1), (new Vector2(-35.4f, 5.7f), 1), (new Vector2(-33.7f, 7.9f), 1), (new Vector2(-31.9f, 10.1f), 1), (new Vector2(-30f, 12.1f), 3),
            (new Vector2(-27.9f, 14f), 1), (new Vector2(-23.2f, 17f), 20), (new Vector2(-20.6f, 17.8f), 1), (new Vector2(-17.8f, 18f), 1), (new Vector2(-15f, 17.5f), 1),
            (new Vector2(-12.5f, 16.3f), 1), (new Vector2(-10.2f, 14.7f), 1),
            // 湯気の柱（反対側）
            (new Vector2(37.1f, 3.5f), 1), (new Vector2(35.4f, 5.7f), 1), (new Vector2(33.7f, 7.9f), 1), (new Vector2(31.9f, 10.1f), 1), (new Vector2(30f, 12.1f), 3),
            (new Vector2(27.9f, 14f), 1), (new Vector2(23.2f, 17f), 20), (new Vector2(20.6f, 17.8f), 1), (new Vector2(17.8f, 18f), 1), (new Vector2(15f, 17.5f), 1),
            (new Vector2(12.5f, 16.3f), 1), (new Vector2(10.2f, 14.7f), 1),
            // 高台のジャンプ台から外輪山へ
            (new Vector2(-43.5f, 11.5f), 1), (new Vector2(-42.3f, 13.7f), 1), (new Vector2(-40.9f, 15.8f), 1), (new Vector2(-39.1f, 17.7f), 3), (new Vector2(-38f, 19.9f), 1),
            (new Vector2(-36.8f, 22.2f), 1), (new Vector2(-34.8f, 23.6f), 20),
            // 高台のジャンプ台から外輪山へ（反対側）
            (new Vector2(43.5f, 11.5f), 1), (new Vector2(42.3f, 13.7f), 1), (new Vector2(40.9f, 15.8f), 1), (new Vector2(39.1f, 17.7f), 3), (new Vector2(38f, 19.9f), 1),
            (new Vector2(36.8f, 22.2f), 1), (new Vector2(34.8f, 23.6f), 20),
            // 上の足場から外へ
            (new Vector2(-7f, 23.5f), 1), (new Vector2(-8.3f, 25.6f), 1), (new Vector2(-10.8f, 25.8f), 1), (new Vector2(-12.3f, 23.6f), 1), (new Vector2(-14.6f, 22.4f), 3),
            (new Vector2(-17.1f, 23.1f), 1), (new Vector2(-18.5f, 25.2f), 1), (new Vector2(-18.1f, 27.8f), 20), (new Vector2(-16.1f, 29.2f), 1),
            // 上の足場から外へ（反対側）
            (new Vector2(7f, 23.5f), 1), (new Vector2(8.3f, 25.6f), 1), (new Vector2(10.8f, 25.8f), 1), (new Vector2(12.3f, 23.6f), 1), (new Vector2(14.6f, 22.4f), 3),
            (new Vector2(17.1f, 23.1f), 1), (new Vector2(18.5f, 25.2f), 1), (new Vector2(18.1f, 27.8f), 20), (new Vector2(16.1f, 29.2f), 1),
            // てっぺんの渡り
            (new Vector2(-5.4f, 25.7f), 1), (new Vector2(-2.6f, 25.5f), 1), (new Vector2(0.2f, 24.8f), 3),
            // てっぺんの渡り（反対側）
            (new Vector2(5.4f, 25.7f), 1), (new Vector2(2.6f, 25.5f), 1),
            // 高い柱から外へ
            (new Vector2(-48f, 19.1f), 1), (new Vector2(-50.6f, 19.1f), 1), (new Vector2(-52.7f, 18.9f), 20), (new Vector2(-52.3f, 20.5f), 1), (new Vector2(-48.3f, 16.9f), 1),
            // 高い柱から外へ（反対側）
            (new Vector2(48f, 19.1f), 1), (new Vector2(50.6f, 19.1f), 1), (new Vector2(52.7f, 18.9f), 20), (new Vector2(52.3f, 20.5f), 1), (new Vector2(48.3f, 16.9f), 1),
            // 中央の柱
            (new Vector2(0f, 11.1f), 20), (new Vector2(0f, 13.9f), 1), (new Vector2(0f, 16.7f), 1), (new Vector2(0f, 19.6f), 1), (new Vector2(0f, 21.5f), 1),
            (new Vector2(0f, 27.1f), 1), (new Vector2(0f, 29.9f), 20),
            // 中洲から中央へ
            (new Vector2(-17.1f, 7.8f), 1), (new Vector2(-14.6f, 9f), 1), (new Vector2(-12.4f, 10.7f), 1), (new Vector2(-9.7f, 10.5f), 20), (new Vector2(-7.6f, 8.7f), 1),
            (new Vector2(-6f, 6.4f), 1), (new Vector2(-4.8f, 4f), 1),
        };

        public static readonly (Vector2, int)[] Wharf =
        {
            // 岸から桟橋へ
            (new Vector2(-18.6f, 3f), 1), (new Vector2(-16.2f, 3.8f), 1), (new Vector2(-13.6f, 3.7f), 3), (new Vector2(-11.4f, 2.5f), 1), (new Vector2(-9.5f, 0.8f), 1),
            (new Vector2(-7.5f, -0.8f), 1), (new Vector2(-5.2f, -1.9f), 1),
            // 岸から桟橋へ（反対側）
            (new Vector2(18.6f, 3f), 1), (new Vector2(16.2f, 3.8f), 1), (new Vector2(13.6f, 3.7f), 3), (new Vector2(11.4f, 2.5f), 1), (new Vector2(9.5f, 0.8f), 1),
            (new Vector2(7.5f, -0.8f), 1), (new Vector2(5.2f, -1.9f), 1),
            // 岸のジャンプ台
            (new Vector2(-22.9f, 4.7f), 1), (new Vector2(-23.6f, 7.3f), 1), (new Vector2(-23.6f, 9.9f), 1), (new Vector2(-21.6f, 11.5f), 1), (new Vector2(-19.1f, 11f), 1),
            (new Vector2(-16.6f, 10f), 1), (new Vector2(-14f, 9.7f), 3), (new Vector2(-11.3f, 10f), 1), (new Vector2(-8.9f, 11f), 1), (new Vector2(-6.7f, 12.6f), 1),
            (new Vector2(-5f, 14.6f), 1), (new Vector2(-3.8f, 17f), 1), (new Vector2(-3.2f, 19.6f), 1), (new Vector2(-3.4f, 22.2f), 20),
            // 岸のジャンプ台（反対側）
            (new Vector2(22.9f, 4.7f), 1), (new Vector2(23.6f, 7.3f), 1), (new Vector2(23.6f, 9.9f), 1), (new Vector2(21.6f, 11.5f), 1), (new Vector2(19.1f, 11f), 1),
            (new Vector2(16.6f, 10f), 1), (new Vector2(14f, 9.7f), 3), (new Vector2(11.3f, 10f), 1), (new Vector2(8.9f, 11f), 1), (new Vector2(6.7f, 12.6f), 1),
            (new Vector2(5f, 14.6f), 1), (new Vector2(3.8f, 17f), 1), (new Vector2(3.2f, 19.6f), 1), (new Vector2(3.4f, 22.2f), 20),
            // 積荷の階段
            (new Vector2(-34.1f, 1.9f), 1), (new Vector2(-35.6f, 3.9f), 1), (new Vector2(-35.6f, 6.5f), 1), (new Vector2(-37f, 8.1f), 1), (new Vector2(-39.4f, 7.1f), 3),
            (new Vector2(-42f, 7.1f), 1), (new Vector2(-44.4f, 6.4f), 1), (new Vector2(-46.1f, 4.5f), 1), (new Vector2(-46.1f, 2f), 1),
            // 積荷の階段（反対側）
            (new Vector2(34.1f, 1.9f), 1), (new Vector2(35.6f, 3.9f), 1), (new Vector2(35.6f, 6.5f), 1), (new Vector2(37f, 8.1f), 1), (new Vector2(39.4f, 7.1f), 3),
            (new Vector2(42f, 7.1f), 1), (new Vector2(44.4f, 6.4f), 1), (new Vector2(46.1f, 4.5f), 1), (new Vector2(46.1f, 2f), 1),
            // 荷台の昇降
            (new Vector2(-31f, 4f), 1), (new Vector2(-31f, 6.9f), 1), (new Vector2(-31f, 9.7f), 1), (new Vector2(-31f, 12.6f), 1), (new Vector2(-31f, 15.4f), 1),
            (new Vector2(-31f, 18.3f), 1), (new Vector2(-31f, 21.1f), 1), (new Vector2(-31f, 24f), 3),
            // 荷台の昇降（反対側）
            (new Vector2(31f, 4f), 1), (new Vector2(31f, 6.9f), 1), (new Vector2(31f, 9.7f), 1), (new Vector2(31f, 12.6f), 1), (new Vector2(31f, 15.4f), 1),
            (new Vector2(31f, 18.3f), 1), (new Vector2(31f, 21.1f), 1), (new Vector2(31f, 24f), 3),
            // ガントリーの上
            (new Vector2(-13.5f, 26.8f), 1), (new Vector2(-12.4f, 29.2f), 1), (new Vector2(-11.2f, 31.5f), 1), (new Vector2(-8.8f, 31.1f), 1), (new Vector2(-6.9f, 31.9f), 3),
            (new Vector2(-4.8f, 33.6f), 1), (new Vector2(-2.3f, 34.4f), 1),
            // ガントリーの上（反対側）
            (new Vector2(13.5f, 26.8f), 1), (new Vector2(12.4f, 29.2f), 1), (new Vector2(11.2f, 31.5f), 1), (new Vector2(8.8f, 31.1f), 1), (new Vector2(6.9f, 31.9f), 3),
            (new Vector2(4.8f, 33.6f), 1), (new Vector2(2.3f, 34.4f), 1),
            // 高い積荷
            (new Vector2(-17.4f, 27.6f), 1), (new Vector2(-18f, 30.1f), 1), (new Vector2(-16.9f, 32.3f), 1), (new Vector2(-18.9f, 32.7f), 1), (new Vector2(-20.7f, 33.1f), 1),
            (new Vector2(-22.9f, 34.4f), 20), (new Vector2(-25.4f, 33.9f), 1), (new Vector2(-27.3f, 32.2f), 1), (new Vector2(-28.8f, 30f), 1), (new Vector2(-30f, 27.7f), 1),
            // 高い積荷（反対側）
            (new Vector2(17.4f, 27.6f), 1), (new Vector2(18f, 30.1f), 1), (new Vector2(16.9f, 32.3f), 1), (new Vector2(18.9f, 32.7f), 1), (new Vector2(20.7f, 33.1f), 1),
            (new Vector2(22.9f, 34.4f), 20), (new Vector2(25.4f, 33.9f), 1), (new Vector2(27.3f, 32.2f), 1), (new Vector2(28.8f, 30f), 1), (new Vector2(30f, 27.7f), 1),
            // 運ばれるコンテナ
            (new Vector2(0f, 8f), 3), (new Vector2(0f, 10.7f), 1), (new Vector2(0f, 13.3f), 1), (new Vector2(0f, 16f), 1), (new Vector2(0f, 18.7f), 1),
            (new Vector2(0f, 21.3f), 20), (new Vector2(0f, 24f), 1),
            // てっぺんのアンカー
            (new Vector2(0f, 33.8f), 20),
            // 灯台
            (new Vector2(-45.9f, 7.8f), 1), (new Vector2(-45.9f, 10.6f), 1), (new Vector2(-45.9f, 13.4f), 1), (new Vector2(-45.9f, 16.2f), 1), (new Vector2(-45.9f, 19f), 20),
            // 積荷から外へ
            (new Vector2(-35f, 9.4f), 1), (new Vector2(-32.4f, 10.5f), 1),
            // 左の外の昇降台
            (new Vector2(-53f, 6f), 1), (new Vector2(-53f, 8.7f), 1), (new Vector2(-53f, 11.3f), 1), (new Vector2(-53f, 14f), 3), (new Vector2(-53f, 16.7f), 1),
            (new Vector2(-53f, 19.3f), 1), (new Vector2(-53f, 22f), 1),
            // 右の岸壁の外
            (new Vector2(47.7f, 1.9f), 1), (new Vector2(49.4f, 3.6f), 1), (new Vector2(51.7f, 4.4f), 20), (new Vector2(47f, 5.8f), 1), (new Vector2(42.4f, 4.4f), 1),
            (new Vector2(42.4f, 2f), 1),
            // 桟橋の下
            (new Vector2(-21f, -2.4f), 1), (new Vector2(-23.7f, -2.4f), 1), (new Vector2(-26.3f, -2.5f), 1), (new Vector2(-29f, -2.5f), 1), (new Vector2(-31.7f, -2.5f), 1),
            (new Vector2(-34.3f, -2.4f), 1), (new Vector2(-37f, -2.4f), 20),
            // 桟橋の下（右）
            (new Vector2(21f, -2.4f), 1), (new Vector2(23.7f, -2.4f), 1), (new Vector2(26.3f, -2.5f), 1), (new Vector2(29f, -2.5f), 1), (new Vector2(31.7f, -2.5f), 1),
            (new Vector2(34.3f, -2.4f), 1), (new Vector2(37f, -2.4f), 20),
            // 右の足場
            (new Vector2(44f, 13.5f), 1), (new Vector2(39.5f, 15.9f), 1), (new Vector2(37.2f, 14.6f), 3), (new Vector2(35.5f, 12.5f), 1), (new Vector2(34.2f, 10.2f), 1),
            (new Vector2(33.5f, 7.6f), 1), (new Vector2(33.3f, 4.9f), 1),
        };

        public static readonly (Vector2, int)[] Yashiki =
        {
            // 太鼓橋を渡る
            (new Vector2(-34f, 0.9f), 1), (new Vector2(-31.6f, 1.6f), 1), (new Vector2(-29.3f, 2.7f), 1), (new Vector2(-26.7f, 3.2f), 1), (new Vector2(-23.9f, 3.3f), 3),
            (new Vector2(-21.1f, 2.8f), 1), (new Vector2(-18.7f, 1.9f), 1), (new Vector2(-16.4f, 1.3f), 1),
            // 鹿威し
            (new Vector2(-37f, 3.4f), 1), (new Vector2(-37.5f, 5.8f), 1), (new Vector2(-38.1f, 8.1f), 1), (new Vector2(-38.6f, 10.5f), 3),
            // 左の松の振り子
            (new Vector2(-39.5f, 3.3f), 1), (new Vector2(-42f, 2.3f), 1), (new Vector2(-47.3f, 2.8f), 1), (new Vector2(-49.3f, 4.5f), 3), (new Vector2(-50.6f, 6.9f), 1),
            (new Vector2(-50.9f, 9.5f), 1), (new Vector2(-50.1f, 12f), 20),
            // 橋から屋敷へ
            (new Vector2(-20.4f, 5f), 1), (new Vector2(-17.8f, 5.5f), 1), (new Vector2(-15f, 5.5f), 3), (new Vector2(-12.5f, 6.6f), 1), (new Vector2(-10.4f, 8.5f), 1),
            (new Vector2(-9.2f, 11f), 1), (new Vector2(-8.8f, 13.8f), 3),
            // 屋敷の前の振り子
            (new Vector2(-5f, 1.6f), 1), (new Vector2(-2.9f, 3.6f), 1), (new Vector2(-0.2f, 4f), 1), (new Vector2(2.4f, 3.2f), 1), (new Vector2(5.2f, 3.2f), 3),
            (new Vector2(10.4f, 5.2f), 1), (new Vector2(12.4f, 7.1f), 1), (new Vector2(13.9f, 9.5f), 1), (new Vector2(14.7f, 12.2f), 20), (new Vector2(14.8f, 15f), 1),
            // 屋敷の縁側
            (new Vector2(-13f, 1.7f), 1),
            // 屋敷から訓練場へ
            (new Vector2(10.1f, 1.6f), 1), (new Vector2(12.1f, 3.6f), 1), (new Vector2(14.7f, 4.1f), 3), (new Vector2(17.4f, 4.4f), 1), (new Vector2(19.8f, 5.9f), 1),
            (new Vector2(21.5f, 8f), 1), (new Vector2(23.6f, 9.8f), 3), (new Vector2(26.1f, 9.6f), 1), (new Vector2(26f, 6.8f), 1), (new Vector2(26f, 4.1f), 1),
            // 木人の上
            (new Vector2(31f, 0.9f), 1), (new Vector2(32.9f, 2.7f), 1), (new Vector2(35.3f, 3.4f), 1), (new Vector2(37.9f, 3.2f), 3), (new Vector2(40.3f, 4f), 1),
            (new Vector2(42.5f, 5.4f), 1), (new Vector2(44.2f, 7.3f), 1), (new Vector2(45.4f, 9.6f), 1), (new Vector2(45.9f, 12.1f), 1),
            // 右の崖の振り子
            (new Vector2(41.1f, 0.9f), 1), (new Vector2(43f, 2.8f), 1), (new Vector2(45.6f, 3.3f), 1), (new Vector2(48.1f, 4.1f), 1), (new Vector2(50f, 6f), 1),
            (new Vector2(50.8f, 8.6f), 1), (new Vector2(50.2f, 11.1f), 20),
            // 鍾乳洞
            (new Vector2(-53.5f, -2.5f), 1), (new Vector2(-52.6f, -5.2f), 1), (new Vector2(-51.3f, -7.3f), 1), (new Vector2(-48.4f, -7.3f), 20), (new Vector2(-45.5f, -7.3f), 1),
            (new Vector2(-42.6f, -7.3f), 1), (new Vector2(-39.8f, -7.3f), 3), (new Vector2(-37.3f, -5.9f), 1), (new Vector2(-34.8f, -4.4f), 1), (new Vector2(-32.4f, -2.9f), 20),
            (new Vector2(-29.8f, -3.6f), 1), (new Vector2(-27.1f, -4.4f), 1), (new Vector2(-24.3f, -4.7f), 20), (new Vector2(-21.5f, -4.1f), 1), (new Vector2(-18.8f, -2.9f), 3),
            (new Vector2(-16.4f, -3.8f), 1), (new Vector2(-14f, -5.4f), 1), (new Vector2(-11.6f, -6.9f), 20), (new Vector2(-8.8f, -7.3f), 1), (new Vector2(-5.9f, -7.3f), 1),
            (new Vector2(-3.1f, -7f), 1), (new Vector2(-0.3f, -6.2f), 20), (new Vector2(2.4f, -6.8f), 1), (new Vector2(5.2f, -7.3f), 1), (new Vector2(8.1f, -7.3f), 3),
            (new Vector2(11f, -7.3f), 1), (new Vector2(16.7f, -7.3f), 1), (new Vector2(19.6f, -7.3f), 20), (new Vector2(22.5f, -7.3f), 1), (new Vector2(25.4f, -7.3f), 3),
            (new Vector2(28.3f, -7.3f), 1), (new Vector2(31.1f, -7.3f), 1), (new Vector2(34f, -7.3f), 20), (new Vector2(36.9f, -7.3f), 1), (new Vector2(39.8f, -7.3f), 3),
            (new Vector2(42.6f, -7.3f), 1), (new Vector2(45.5f, -7.3f), 1), (new Vector2(48.4f, -7.3f), 20), (new Vector2(51.3f, -7.3f), 1), (new Vector2(52.6f, -5.2f), 1),
            (new Vector2(53.5f, -2.5f), 1),
        };
    }
}
