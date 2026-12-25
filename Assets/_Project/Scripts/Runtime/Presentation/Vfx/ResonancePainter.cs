using UnityEngine;

namespace Airerage.Runtime.Presentation.Vfx
{
    /// <summary>
    /// ストックホルダーの共鳴の光（魔法陣・光の玉・ガードの膜）を描く部品（docs/28 4 章）。色はどれもコアと同じ 1 色。
    /// 見る人がどの角度からでも陣の形が分かるように、魔法陣はワイヤーの向きへまっすぐ立てず、カメラの側へ傾ける（アニメの嘘のパース）。
    /// </summary>
    public static class ResonancePainter
    {
        private static readonly int ColorId = Shader.PropertyToID("_Color");
        private static readonly int OpenId = Shader.PropertyToID("_Open");
        private static readonly int FadeId = Shader.PropertyToID("_Fade");
        private static readonly int StrengthId = Shader.PropertyToID("_Strength");
        private static readonly int StarId = Shader.PropertyToID("_Star");
        private static readonly int CoreId = Shader.PropertyToID("_Core");
        private static readonly int CoverId = Shader.PropertyToID("_Cover");
        private static readonly int FrontId = Shader.PropertyToID("_Front");
        private static readonly int HitId = Shader.PropertyToID("_Hit");
        private static readonly int FlashId = Shader.PropertyToID("_Flash");

        // 陣の 3 枚（外の輪・六角形・中の輪）の、回る速さ（度/秒）と、向いている方への重なりのずれ（半径に対する割合）。
        private static readonly float[] Spins = { 38f, -64f, 120f };
        private static readonly float[] Depths = { 0f, 0.16f, 0.34f };
        private static readonly float[] Late = { 0f, 0.22f, 0.40f };

        /// <summary>direction へ向けて撃つ魔法陣の面の向き（面の法線を、撃つ向きとカメラの間に置く）。</summary>
        public static Quaternion Facing(Vector2 direction, float lean = 0.72f)
        {
            Vector3 along = new Vector3(direction.x, direction.y, 0f).normalized;
            Vector3 normal = (along + Vector3.back * lean).normalized;
            return Quaternion.LookRotation(normal, Vector3.Cross(normal, new Vector3(-along.y, along.x, 0f)).normalized);
        }

        /// <summary>
        /// 魔法陣。open は開き具合（0〜1。外の輪から順に線が引かれる）、fade は消え残り（1 = 全部）、time は回る時刻（秒）。
        /// </summary>
        public static void Circle(VfxPool pool, VfxKit kit, Vector3 center, Quaternion facing, float radius, float open, float fade, float time, Color color,
            int layers = 3, int order = 0)
        {
            if (open <= 0f || fade <= 0f)
            {
                return;
            }
            Vector3 normal = facing * Vector3.forward;
            // 陣の後ろに、同じ色の濃い影を敷く（明るい空の前でも線が沈まない）。
            pool.Block.SetColor(ColorId, Color.Lerp(WindTone.From(color).Deep, color, 0.35f));
            pool.Block.SetFloat(StrengthId, 1.1f * open * fade);
            pool.Block.SetFloat(StarId, 0f);
            pool.Block.SetFloat(CoreId, 0f);
            pool.Block.SetFloat(CoverId, 0.8f);
            pool.Draw(kit.Strip, kit.Glow, center - normal * 0.02f, facing, Vector3.one * (radius * 3.1f), order);
            for (int i = 0; i < layers && i < kit.CircleLayers.Length; i++)
            {
                float own = Mathf.Clamp01((open - Late[i]) / (1f - Late[i]));
                if (own <= 0f)
                {
                    continue;
                }
                // 開くときは少し行きすぎてから収まる。
                float size = radius * (1f + 0.28f * Mathf.Sin(own * Mathf.PI) * (1f - own)) * Mathf.Lerp(0.55f, 1f, EaseOut(own));
                pool.Block.SetColor(ColorId, color);
                pool.Block.SetFloat(OpenId, own);
                pool.Block.SetFloat(FadeId, fade);
                pool.Draw(kit.CircleLayers[i], kit.Circle, center + normal * (radius * Depths[i]),
                    facing * Quaternion.Euler(0f, 0f, time * Spins[i] + (1f - own) * 160f * Mathf.Sign(Spins[i])), Vector3.one * size, order + 1);
            }
        }

        /// <summary>やわらかい光の玉（star を上げると十字のきらめき）。radius は光が届く半径（m）。</summary>
        public static void Glow(VfxPool pool, VfxKit kit, Vector3 center, Quaternion facing, float radius, float strength, float star, Color color, float cover = 0.6f,
            int order = 0)
        {
            if (strength <= 0.01f)
            {
                return;
            }
            pool.Block.SetColor(ColorId, color);
            pool.Block.SetFloat(StrengthId, strength);
            pool.Block.SetFloat(StarId, star);
            pool.Block.SetFloat(CoverId, cover);
            pool.Draw(kit.Strip, kit.Glow, center, facing, Vector3.one * (radius * 2f), order);
        }

        /// <summary>
        /// 体を包む光の膜。front は開き始める向き、hit は攻撃を受けた向き、hitAge は受けてからの進み具合（0〜1。1 = 受けていない）。
        /// </summary>
        public static void Film(VfxPool pool, VfxKit kit, Vector3 center, Vector3 radii, float open, Vector3 front, Vector3 hit, float hitAge, float flash, Color color)
        {
            if (open <= 0f)
            {
                return;
            }
            pool.Block.SetColor(ColorId, color);
            pool.Block.SetFloat(OpenId, open);
            pool.Block.SetVector(FrontId, front);
            pool.Block.SetVector(HitId, new Vector4(hit.x, hit.y, hit.z, Mathf.Clamp01(hitAge)));
            pool.Block.SetFloat(FlashId, flash);
            pool.Draw(kit.Ball, kit.Film, center, Quaternion.identity, radii, 2);
        }

        public static float EaseOut(float t)
        {
            t = 1f - Mathf.Clamp01(t);
            return 1f - t * t * t;
        }
    }
}
