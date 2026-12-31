using System.Collections.Generic;
using Airerage.Core.Combat;
using UnityEngine;

namespace Airerage.Runtime.Presentation.Vfx
{
    /// <summary>
    /// STORM RUNNER の技の風（docs/28 3 章）。1 人分。毎フレーム「攻撃を始めてから何ティック目か」だけから描き直すので、巻き戻っても・止まっても
    /// （ヒットストップ）ずれない。攻撃が終わったりキャンセルされたりした後は、出ていた風がその場でちぎれて消えるまで描く（Linger）。
    /// 形の言葉は 2 つ。蹴りの軌道はくっきりした三日月 → その先へ飛ぶ風の刃 → かけら（WindSheet）。体や場所を包む広い風（竜巻・錐・殻・
    /// 風の帯・足もと）は、背景が透けるもやと筋と細い線（WindVeil。ユーザーの要望、2026-12-25）。
    /// 位置は体の真ん中から。右を向いた形で書き、左向きは裏返す。
    /// </summary>
    public sealed class StormWind
    {
        /// <summary>DOWNBURST で飛び込む向き（度。横が 0、下が負。CharacterPresets.StormRunner の動きと同じ）。</summary>
        public const float DiveDegrees = -48.8f;

        // 攻撃が終わった後も、出ていた風を描き続ける長さ（ティック）。
        private const float LingerTicks = 40f;

        // DOWNBURST で飛び込み始めるティック（CharacterPresets.StormRunner の判定の始まり）。
        private const float DiveStart = 12f;
        private const float TicksPerSecond = 60f;

        private readonly VfxKit _kit;
        private readonly VfxPool _pool;
        private readonly List<Cast> _casts = new List<Cast>();

        private sealed class Cast
        {
            public AttackSlot Slot;
            public int Serial;
            public float Clock;
            public Vector3 Center;
            public int Facing;
            public float Speed01;
            public WindTone Tone;
            public bool Live;
            public float EndedAt = -1f;
            // 足場に着いたとき（clock）と、その所。
            public float LandedAt = -1f;
            public Vector3 LandedPoint;
        }

        public StormWind(string name, int layer = 0)
        {
            _kit = VfxKit.Load();
            _pool = new VfxPool(name, layer);
        }

        /// <summary>描いている部品の数（テスト用）。</summary>
        public int Shown => _pool.Shown;

        public void Begin()
        {
            _pool.Begin();
            foreach (Cast cast in _casts)
            {
                cast.Live = false;
            }
        }

        public void End()
        {
            float step = Time.deltaTime * TicksPerSecond;
            for (int i = _casts.Count - 1; i >= 0; i--)
            {
                Cast cast = _casts[i];
                if (!cast.Live)
                {
                    if (cast.EndedAt < 0f)
                    {
                        cast.EndedAt = cast.Clock;
                    }
                    cast.Clock += step;
                    if (cast.Clock - cast.EndedAt > LingerTicks)
                    {
                        _casts.RemoveAt(i);
                        continue;
                    }
                }
                Draw(cast);
            }
            _pool.End();
        }

        public void Hide()
        {
            _casts.Clear();
            _pool.Hide();
        }

        /// <summary>出ていた技の風を、続きを描かずに捨てる（撃破されたとき。散った羽根は残る）。</summary>
        public void DropWind()
        {
            _casts.Clear();
        }

        public void Dispose()
        {
            _casts.Clear();
            _pool.Dispose();
        }

        /// <summary>攻撃の今の様子を渡す（毎フレーム）。clock は攻撃を始めてからのティック、speed01 は走りの速さ（STORM DASH だけ）。</summary>
        public void Attack(AttackSlot slot, int serial, float clock, Vector3 center, int facing, float speed01, in WindTone tone)
        {
            Cast cast = null;
            foreach (Cast found in _casts)
            {
                if (found.Serial == serial && found.Slot == slot)
                {
                    cast = found;
                }
            }
            if (cast == null)
            {
                cast = new Cast { Serial = serial, Slot = slot };
                _casts.Add(cast);
            }
            cast.Clock = clock;
            cast.Center = center;
            cast.Facing = facing;
            cast.Speed01 = speed01;
            cast.Tone = tone;
            cast.Live = true;
            cast.EndedAt = -1f;
            if (cast.LandedAt > clock)
            {
                cast.LandedAt = -1f;
            }
        }

        /// <summary>攻撃 serial の途中で、または終わりと同時に、足場に着いた（DOWNBURST の衝撃の輪を出す）。</summary>
        public void Land(int serial, Vector3 center)
        {
            foreach (Cast cast in _casts)
            {
                if (cast.Serial == serial && cast.LandedAt < 0f && cast.EndedAt < 0f && cast.Clock >= DiveStart)
                {
                    cast.LandedAt = cast.Clock;
                    cast.LandedPoint = center;
                }
            }
        }

        private void Draw(Cast cast)
        {
            switch (cast.Slot)
            {
                case AttackSlot.Ground:
                    Dash(cast);
                    break;
                case AttackSlot.AirNeutral:
                    Whirl(cast);
                    break;
                case AttackSlot.AirSide:
                    Gale(cast);
                    break;
                case AttackSlot.AirUp:
                    Rise(cast);
                    break;
                case AttackSlot.AirDown:
                    Downburst(cast);
                    break;
            }
        }

        // ---------------------------------------------------------------- 通常の攻撃

        // GALE SLASH: 2 段蹴り。1 段目（少し斜め上）と 2 段目（少し斜め下。逆の回り・大きい）が、それぞれ「蹴りの軌道の円盤 → 立った風の刃」を出す。
        // 刃の先が、その段の判定（CharacterPresets.StormRunner）の先の端まで、判定が出ている間に届く。
        private void Gale(Cast cast)
        {
            float c = cast.Clock;
            Kick(cast, 4.2f, 17f, 1f, 1.12f, 1.24f, 0.25f, 0f);
            Kick(cast, 12.2f, -16f, -1f, 1.42f, 1.92f, -0.12f, 0.45f);
            for (int i = 0; i < 3; i++)
            {
                Vector2 toward = Direction(-16f + 3f * (i - 1));
                Wisp(cast, Life(c, 13f + i * 0.7f, 11f), new Vector2(0.6f + 0.3f * i, -0.2f + 0.5f * (i - 1)), toward, 2.6f, 0.2f, 1.2f, 0.9f, i * 0.37f);
            }
            Vector2 tip = Direction(-16f) * 1.9f;
            WindPainter.Shards(_pool, _kit, cast.Tone, At(cast, tip.x, tip.y), Quaternion.AngleAxis(-16f * cast.Facing, Vector3.forward), Life(c, 14f, 20f), 2.0f, 0.14f, 0.4f, 0.75f,
                Vector3.zero, cast.Facing);
        }

        // 蹴り 1 段の風。degrees は蹴る向き、swing は振る向き（1 = 下から上、−1 = 上から下）、size は刃の大きさ、reach は刃の真ん中が届く距離。
        private void Kick(Cast cast, float start, float degrees, float swing, float size, float reach, float height, float seed)
        {
            float c = cast.Clock;
            if (cast.EndedAt >= 0f && cast.EndedAt < start)
            {
                return;
            }
            var flip = new Vector3(1f, swing, 1f);
            Slash(_kit.Crescent, cast, c, start, 2.8f, 13f, new Vector2(0.2f, height), Turn(cast.Facing, degrees * 0.8f, 62f), flip * (size * 1.08f), 14f * swing);
            Slash(_kit.ThinCrescent, cast, c, start + 0.5f, 2.8f, 16f, new Vector2(0.18f, height + 0.12f * swing), Turn(cast.Facing, degrees * 0.8f, 57f), flip * (size * 1.3f), 20f * swing, 0.85f);

            float go = EaseOut(Life(c, start + 0.6f, 7f));
            Vector2 toward = Direction(degrees);
            Vector2 blade = toward * Mathf.Lerp(0f, reach, go) + new Vector2(0f, height * 0.4f);
            float grow = Mathf.Lerp(0.6f, 1f, go) * size;
            Slash(_kit.Blade, cast, c, start + 0.6f, 2f, 12f, blade, Turn(cast.Facing, degrees, 0f), new Vector3(1.02f, 1f * swing, 1f) * grow, 5f * swing);
            Slash(_kit.Blade, cast, c, start + 1.4f, 2.2f, 11f, blade - toward * (0.38f * size), Turn(cast.Facing, degrees + 8f * swing, 0f), new Vector3(0.84f, 0.8f * swing, 0.85f) * grow,
                7f * swing, 0.7f);
            Slash(_kit.ThinCrescent, cast, c, start + 1.1f, 2.2f, 14f, blade + toward * 0.06f, Turn(cast.Facing, degrees, 0f), new Vector3(1.05f, 0.92f * swing, 1f) * grow, 8f * swing, 0.85f);
        }

        // 空中・上: 後ろへ宙返りする蹴りの軌道（画面の面の大きな三日月）→ 上へ飛ぶ風の刃と、巻き上がる筋。
        private void Rise(Cast cast)
        {
            float c = cast.Clock;
            const float start = 4.5f;
            Slash(_kit.Crescent, cast, c, start, 6.5f, 17f, new Vector2(0.08f, 0.02f), Turn(cast.Facing, 78f, 14f), Vector3.one * 1.45f, 16f);
            Slash(_kit.ThinCrescent, cast, c, start + 0.8f, 6.5f, 21f, new Vector2(0.06f, 0.05f), Turn(cast.Facing, 84f, 10f), Vector3.one * 1.72f, 22f, 0.9f);

            float go = EaseOut(Life(c, start + 2f, 8f));
            var blade = new Vector2(0.05f, Mathf.Lerp(0.1f, 1.85f, go));
            float grow = Mathf.Lerp(0.6f, 1f, go);
            Slash(_kit.Blade, cast, c, start + 2f, 2.4f, 13f, blade, Turn(cast.Facing, 90f, 0f), new Vector3(1.4f, 1.75f, 1.4f) * grow, -4f);
            Slash(_kit.Blade, cast, c, start + 3f, 2.4f, 12f, blade + new Vector2(0f, -0.5f), Turn(cast.Facing, 90f, 0f), new Vector3(1.15f, 1.35f, 1.2f) * grow, -6f, 0.75f);
            Slash(_kit.ThinCrescent, cast, c, start + 2.6f, 2.4f, 17f, blade + new Vector2(0f, 0.1f), Turn(cast.Facing, 90f, 0f), new Vector3(1.45f, 1.6f, 1.5f) * grow, -8f, 0.9f);

            for (int i = 0; i < 4; i++)
            {
                float t = Life(c, start + 1.5f + i * 0.8f, 12f);
                Streak(cast, t, new Vector2(-1.15f + 0.76f * i, -0.5f + 0.25f * (i & 1)), Vector2.up, 2.6f, 0.11f, 1.2f, i * 0.41f);
            }
            WindPainter.Shards(_pool, _kit, cast.Tone, At(cast, 0f, 1.2f), Quaternion.Euler(0f, 0f, 90f), Life(c, start + 3f, 22f), 1.9f, 0.14f, 0.5f, 0.6f, Vector3.zero);
        }

        // WHIRLWIND: 体を包む透ける竜巻（壁の筒 2 重と、巻き上がる細い帯）と、1 回転ごとの横薙ぎの輪。
        private void Whirl(Cast cast)
        {
            float c = cast.Clock;
            float open = EaseOut(Mathf.Clamp01((c - 1.5f) / 6f));
            float close = Mathf.Clamp01((c - 19f) / 12f);
            if (c > 1.5f && close < 1f)
            {
                float spin = -c * 24f;
                float wide = 1.8f * open * (1f + 0.3f * close);
                var size = new Vector3(wide, 3.3f * Mathf.Lerp(0.5f, 1f, open), wide);
                Vector3 foot = At(cast, 0f, -1.35f);
                for (int i = 0; i < 2; i++)
                {
                    WindVeil wall = WindVeil.Default;
                    wall.Flow = new Vector4(i == 0 ? 2f : 3f, i == 0 ? 1.1f : 1.6f, i == 0 ? 1.5f : 2.4f, 0.2f + 0.45f * i);
                    wall.Head = 2f;
                    wall.Tail = -2f;
                    wall.Inner = 0.4f;
                    wall.Outer = 0.5f;
                    wall.Fresnel = 0.85f;
                    wall.FresnelPower = 0.9f;
                    wall.Haze = i == 0 ? 0.3f : 0.12f;
                    wall.Streak = i == 0 ? 0.35f : 0.5f;
                    wall.Line = i == 0 ? 0.35f : 0.75f;
                    wall.Cut = close;
                    wall.Opacity = i == 0 ? 0.8f : 0.7f;
                    wall.Order = 1;
                    Vector3 shell = size * (i == 0 ? 1f : 0.78f);
                    shell.y = size.y * (i == 0 ? 1f : 1.06f);
                    WindPainter.Veil(_pool, _kit, _kit.Funnel, wall, cast.Tone, foot, Quaternion.Euler(0f, spin * (i == 0 ? 1f : 1.35f), 0f), shell);
                }
                for (int i = 0; i < 3; i++)
                {
                    WindVeil band = WindVeil.Default;
                    band.Flow = new Vector4(1.4f, 0.6f, 2f, 0.13f + 0.31f * i);
                    band.Inner = band.Outer = 0.5f;
                    band.TailSoft = 0.7f;
                    band.Head = 1f;
                    band.HeadSoft = 0.4f;
                    band.Haze = 0.34f;
                    band.Streak = 0.55f;
                    band.Line = 0.7f;
                    band.Cut = close;
                    band.Opacity = 0.85f - 0.15f * i;
                    band.Order = 2;
                    WindPainter.Veil(_pool, _kit, _kit.RisingCoil, band, cast.Tone, foot, Quaternion.Euler(0f, spin * (1.1f + 0.12f * i) + 120f * i, 0f), new Vector3(size.x, size.y * (1f + 0.05f * i), size.z) * (1.04f - 0.12f * i));
                }
            }
            for (int i = 0; i < 3; i++)
            {
                float start = 3f + 6f * i;
                bool last = i == 2;
                float size = last ? 2.2f : 1.75f + 0.12f * i;
                float height = last ? 0.1f : i == 0 ? -0.45f : 0.4f;
                float lean = last ? 4f : i == 0 ? 9f : -8f;
                Slash(_kit.Crescent, cast, c, start, 3.4f, last ? 15f : 11f, new Vector2(0f, height), Turn(cast.Facing, lean, 70f), Vector3.one * size, 70f);
                Slash(_kit.ThinCrescent, cast, c, start + 0.5f, 3.6f, last ? 19f : 13f, new Vector2(0f, height + 0.06f), Turn(cast.Facing, lean, 70f), Vector3.one * (size + 0.14f), 95f, 0.9f);
                // 奥を回る半分（体の後ろを通る）。
                Slash(_kit.ThinCrescent, cast, c, start + 1.5f, 3.6f, last ? 16f : 11f, new Vector2(0f, height), Turn(cast.Facing, lean, 70f, 175f), Vector3.one * size, 70f, 0.8f);
            }
            WindPainter.Shards(_pool, _kit, cast.Tone, At(cast, 0f, 0.2f), Quaternion.identity, Life(c, 16.5f, 24f), 2.4f, 0.15f, 1.2f, 0f, Vector3.up * 0.4f, cast.Facing);
        }

        // DOWNBURST: 足もとへ集まる風（溜め）→ 飛び込む向きの、錐のような殻とらせん → 着いた所に広がる輪。
        private void Downburst(Cast cast)
        {
            float c = cast.Clock;
            const float strike = DiveStart;
            const float end = 22f;
            Vector2 dive = Direction(DiveDegrees);
            if (c < strike + 1f && cast.Live)
            {
                Gather(cast.Tone, At(cast, 0f, -0.1f), c / strike, 2.3f, cast.Facing, true);
            }
            // 着地したら・途中で終わったら、錐はすぐほどける。
            float stop = cast.LandedAt >= 0f ? cast.LandedAt : cast.EndedAt >= 0f ? Mathf.Clamp(cast.EndedAt, strike, end) : end;
            float open = EaseOut(Mathf.Clamp01((c - strike + 1f) / 3.5f));
            float close = Mathf.Clamp01((c - stop) / 9f);
            if (c > strike - 1f && close < 1f && (cast.EndedAt < 0f || cast.EndedAt > strike - 1f))
            {
                Quaternion turn = Turn(cast.Facing, DiveDegrees, 0f);
                float reach = Mathf.Lerp(1.3f, 2.95f, open);
                Vector3 tip = At(cast, dive.x * reach, dive.y * reach);
                // 空気を押しのける錐: 外は淡く大きく、中は細く明るい。
                for (int i = 0; i < 2; i++)
                {
                    WindVeil shell = WindVeil.Default;
                    shell.Flow = new Vector4(i == 0 ? 1.1f : 0.9f, i == 0 ? 3f : 2f, i == 0 ? -3.4f : -5f, 0.2f + 0.5f * i);
                    shell.Head = 1.3f;
                    shell.HeadSoft = 0.3f;
                    shell.Tail = -0.05f + 0.4f * close;
                    shell.TailSoft = 0.85f;
                    shell.Inner = shell.Outer = 0.001f;
                    shell.Fresnel = 0.8f;
                    shell.FresnelPower = 0.9f;
                    shell.Haze = i == 0 ? 0.34f : 0.5f;
                    shell.Streak = i == 0 ? 0.5f : 0.6f;
                    shell.Line = i == 0 ? 0.6f : 0.8f;
                    shell.Cut = close;
                    shell.Glow = i == 0 ? 1.25f : 1.5f;
                    shell.Opacity = i == 0 ? 0.85f : 0.9f;
                    shell.Order = 2 + i;
                    float back = 0.12f * i;
                    Vector3 size = i == 0 ? new Vector3(3.6f * cast.Facing, 1.3f * open, 1.3f * open) : new Vector3(1.9f * cast.Facing, 0.62f * open, 0.62f * open);
                    WindPainter.Veil(_pool, _kit, _kit.Bow, shell, cast.Tone, tip - new Vector3(dive.x * cast.Facing, dive.y, 0f) * back, turn, size);
                }
                // 先の、空気を切る細い弧。
                WindVeil edge = WindVeil.Default;
                edge.Flow = new Vector4(0.6f, 0.5f, 2.2f, 0.1f);
                edge.Haze = 0.5f;
                edge.Streak = 0.4f;
                edge.Inner = edge.Outer = 0.5f;
                edge.TailSoft = edge.HeadSoft = 0.4f;
                edge.Cut = close;
                edge.Glow = 1.5f;
                edge.Order = 4;
                Vector3 front = tip - new Vector3(dive.x * cast.Facing, dive.y, 0f) * 0.78f;
                WindPainter.Veil(_pool, _kit, _kit.ThinCrescent, edge, cast.Tone, front, turn, new Vector3(0.84f * cast.Facing, 0.92f, 0.9f) * open);

                // 体の周りを巻くらせん（軸は飛び込む向き）。
                Quaternion along = Quaternion.AngleAxis((DiveDegrees + 90f) * cast.Facing, Vector3.forward);
                for (int i = 0; i < 2; i++)
                {
                    WindVeil band = WindVeil.Default;
                    band.Flow = new Vector4(1.3f, 0.6f, 2.6f, 0.3f * i);
                    band.Inner = band.Outer = 0.5f;
                    band.TailSoft = 0.6f;
                    band.HeadSoft = 0.3f;
                    band.Haze = 0.3f;
                    band.Streak = 0.6f;
                    band.Cut = close;
                    band.Opacity = 0.9f;
                    band.Order = 2;
                    WindPainter.Veil(_pool, _kit, _kit.Coil, band, cast.Tone, At(cast, dive.x * 0.5f, dive.y * 0.5f), along * Quaternion.Euler(0f, -c * 34f + 180f * i, 0f),
                        new Vector3(1.02f, 2.6f, 1.02f) * Mathf.Lerp(0.6f, 1f, open));
                }
                for (int i = 0; i < 4; i++)
                {
                    float side = -0.9f + 0.6f * i;
                    Vector2 from = dive * -0.4f + new Vector2(-dive.y, dive.x) * side;
                    Wisp(cast, Mathf.Clamp01(0.32f + 0.6f * close), from, dive, 3.2f - 0.6f * Mathf.Abs(side), i % 2 == 0 ? 0.34f : 0.2f, 0f, 0.9f, 0.29f * i, i % 2 == 0 ? 0.45f : -0.45f);
                }
            }
            if (cast.LandedAt >= 0f)
            {
                // 着地した所には判定がないので、攻撃に見えない大きさ・薄さにする。
                float t = (c - cast.LandedAt) / 22f;
                Shockwave(cast.Tone, cast.LandedPoint + Vector3.down * 0.86f, t, 2f, cast.Facing, 0.9f, true);
                WindPainter.Shards(_pool, _kit, cast.Tone, cast.LandedPoint + Vector3.down * 0.7f, Quaternion.Euler(0f, 0f, 90f), t, 2f, 0.14f, 0.4f, 0.35f, Vector3.zero);
            }
        }

        // STORM DASH: 前で風を切る殻と、後ろへ流れる帯、足もとの渦。速いほど長く濃い。
        private void Dash(Cast cast)
        {
            float c = cast.Clock;
            float s = Mathf.Clamp01(cast.Speed01);
            float open = EaseOut(Mathf.Clamp01(c / 7f));
            float close = cast.EndedAt >= 0f ? Mathf.Clamp01((c - cast.EndedAt) / 10f) : 0f;
            if (close < 1f)
            {
                float radius = Mathf.Lerp(0.95f, 1.12f, s) * open;
                float stretch = Mathf.Lerp(1.7f, 3f, s);
                Vector3 nose = At(cast, 1.42f, 0f);
                // 前で空気を押しのける殻（外は淡い空気の厚み、中は速い筋）。
                for (int i = 0; i < 2; i++)
                {
                    WindVeil shell = WindVeil.Default;
                    shell.Flow = new Vector4(0.9f, i == 0 ? 3f : 2f, (i == 0 ? -2.4f : -3.6f) - 1.6f * s, 0.4f + 0.3f * i);
                    shell.Head = 1.3f;
                    shell.HeadSoft = 0.32f;
                    shell.Tail = -0.05f + 0.3f * close;
                    shell.TailSoft = 0.9f;
                    shell.Inner = shell.Outer = 0.001f;
                    shell.Fresnel = 0.82f;
                    shell.FresnelPower = 0.9f;
                    shell.Haze = i == 0 ? 0.3f : 0.16f;
                    shell.Streak = i == 0 ? 0.35f : 0.55f;
                    shell.Line = i == 0 ? 0.45f : 0.7f;
                    shell.Cut = close;
                    shell.Opacity = (0.6f + 0.3f * s) * (i == 0 ? 1f : 0.8f);
                    shell.Order = 2;
                    float narrow = i == 0 ? 1f : 0.74f;
                    WindPainter.Veil(_pool, _kit, _kit.Bow, shell, cast.Tone, nose, Quaternion.identity, new Vector3(stretch * (i == 0 ? 1f : 1.2f) * cast.Facing, radius * narrow, radius * narrow));
                }
                // 空気を切る細い弧（前の縁。2 枚が交互に濃くなる）。
                for (int i = 0; i < 2; i++)
                {
                    float beat = 0.5f + 0.5f * Mathf.Sin(c * 0.45f + Mathf.PI * i);
                    WindVeil edge = WindVeil.Default;
                    edge.Flow = new Vector4(0.5f, 0.5f, 1.8f, 0.5f * i);
                    edge.HeadSoft = edge.TailSoft = 0.42f;
                    edge.Inner = edge.Outer = 0.5f;
                    edge.Haze = 0.4f;
                    edge.Streak = 0.45f;
                    edge.Cut = close;
                    edge.Opacity = Mathf.Lerp(0.45f, 0.95f, beat) * (0.7f + 0.3f * s);
                    edge.Glow = 1.4f;
                    edge.Order = 3;
                    float size = (1.05f + 0.16f * i) * open;
                    WindPainter.Veil(_pool, _kit, _kit.ThinCrescent, edge, cast.Tone, At(cast, 0.36f - 0.12f * i + 0.18f * s, 0.02f), Turn(cast.Facing, 3f - 6f * i, 0f),
                        new Vector3(size * (0.95f + 0.2f * s) * cast.Facing, size, size));
                }
                // 踏み込むたびに、足もとに輪が残る。
                for (int i = 0; i < 2; i++)
                {
                    float since = Mathf.Repeat(c, 11f) + 11f * i;
                    if (c > 11f && c >= since)
                    {
                        float metres = Mathf.Lerp(12f, 28f, s) * since / TicksPerSecond;
                        Shockwave(cast.Tone, At(cast, -0.1f - metres, -0.86f), since / 20f, 1.15f + 0.4f * s, cast.Facing, 0.8f, true);
                    }
                }
                for (int i = 0; i < 5; i++)
                {
                    float height = Mathf.Lerp(-0.72f, 0.82f, i / 4f) + 0.05f * Mathf.Sin(c * 0.5f + i * 2f);
                    float length = Mathf.Lerp(2f, 6f, s) * (i % 2 == 0 ? 1f : 0.72f) * open;
                    float width = i % 2 == 0 ? 0.5f : 0.24f;
                    Ribbon(cast, new Vector2(0.15f - 0.35f * (i % 3), height), length, width, close, 0.23f * i, 1f);
                }
                // 足もとの渦（寝かせた三日月が回る）。
                WindVeil swirl = WindVeil.Default;
                swirl.Flow = new Vector4(1f, 1f, 2f, 0.6f);
                swirl.Haze = 0.3f;
                swirl.Streak = 0.5f;
                swirl.HeadSoft = 0.35f;
                swirl.Cut = close;
                swirl.Opacity = 0.8f;
                WindPainter.Veil(_pool, _kit, _kit.Crescent, swirl, cast.Tone, At(cast, -0.15f, -0.78f), Turn(cast.Facing, 0f, 78f, c * 16f), Vector3.one * (0.95f * open));
            }
            // 蹴り出し: 足もとの輪と、後ろへ飛ぶかけら。
            Shockwave(cast.Tone, At(cast, -0.2f - 0.12f * c, -0.84f), Life(c, 0f, 16f), 1.7f, cast.Facing, 0.8f, true);
            WindPainter.Shards(_pool, _kit, cast.Tone, At(cast, -0.3f, -0.5f), Quaternion.identity, Life(c, 1f, 22f), 1.8f, 0.12f, 0.2f, 0.8f, Vector3.up * 0.3f, -cast.Facing);
        }

        // ---------------------------------------------------------------- 溜め・強化

        /// <summary>風が真ん中へ集まる（progress 0 → 1）。soft なら、背景が透ける風で描く。</summary>
        public void Gather(in WindTone tone, Vector3 center, float progress, float radius, int facing, bool soft = false)
        {
            for (int i = 0; i < 3; i++)
            {
                float p = Mathf.Repeat(progress * 1.4f + i / 3f, 1f);
                float size = Mathf.Lerp(radius, 0.35f, p * p * (3f - 2f * p));
                Mesh mesh = i == 1 ? _kit.ThinCrescent : _kit.Crescent;
                Quaternion turn = Turn(facing, 24f * (i - 1), 58f + 8f * i, progress * 420f + 120f * i);
                if (soft)
                {
                    WindVeil veil = WindVeil.Default;
                    veil.Flow = new Vector4(0.9f, 1f, 2.4f, 0.31f * i);
                    veil.Haze = 0.26f;
                    veil.Streak = 0.6f;
                    veil.HeadSoft = 0.35f;
                    veil.Opacity = Mathf.Clamp01(progress * 4f) * Mathf.Sin(p * Mathf.PI);
                    WindPainter.Veil(_pool, _kit, mesh, veil, tone, center, turn, Vector3.one * size);
                    continue;
                }
                WindSheet sheet = WindSheet.Default;
                sheet.Flow = new Vector4(1f, 1f, 3f, 0.31f * i);
                sheet.Cut = 0.65f * (1f - Mathf.Sin(p * Mathf.PI));
                sheet.Rough = 0.8f;
                sheet.Opacity = Mathf.Clamp01(progress * 4f);
                WindPainter.Draw(_pool, _kit, mesh, sheet, tone, center, turn, Vector3.one * size);
            }
        }

        /// <summary>
        /// ウインドクローク: 体に沿って巻き上がっては消える帯。age は始めてからの秒、left は残りの秒。始まりには、足もとから大きく巻き上がる。
        /// </summary>
        public void Cloak(in WindTone tone, Vector3 center, int facing, float age, float left)
        {
            float start = Mathf.Clamp01(age / 0.45f);
            if (start < 1f)
            {
                for (int i = 0; i < 2; i++)
                {
                    WindSheet rise = WindSheet.Default;
                    rise.Flow = new Vector4(1.4f, 1f, 2.4f, 0.4f * i);
                    rise.Head = Mathf.Lerp(0f, 1.2f, EaseOut(start * 1.6f));
                    rise.Tail = Mathf.Lerp(-0.6f, 0.9f, start);
                    rise.Inner = 0.35f;
                    rise.Outer = 0.2f;
                    rise.Cut = start * start;
                    rise.Order = 2;
                    float wide = Mathf.Lerp(0.9f, 1.9f, EaseOut(start));
                    WindPainter.Draw(_pool, _kit, _kit.RisingCoil, rise, tone, center + Vector3.down * 0.95f, Quaternion.Euler(0f, -age * 900f + 180f * i, 0f), new Vector3(wide, 3f, wide));
                }
                Shockwave(tone, center + Vector3.down * 0.84f, start, 2.2f, facing, 0.8f);
                WindPainter.Shards(_pool, _kit, tone, center, Quaternion.identity, Mathf.Clamp01(age / 0.55f), 1.7f, 0.13f, 0.6f, 0f, Vector3.up * 0.7f, facing);
            }
            // 帯を 3 本、時間をずらしてくり返す。1 本ごとに傾きと高さを変えて、同じ形が続かないようにする。
            const float period = 0.95f;
            for (int i = 0; i < 3; i++)
            {
                float time = age / period + i / 3f;
                int lap = Mathf.FloorToInt(time);
                float p = time - lap;
                float vary = Mathf.Repeat(lap * 0.618f + i * 0.37f, 1f);
                WindSheet band = WindSheet.Default;
                band.Flow = new Vector4(1f, 1f, 1.6f, vary);
                band.Head = Mathf.Lerp(0.05f, 1.25f, p);
                band.Tail = Mathf.Lerp(-0.6f, 0.75f, p);
                band.TailSoft = 0.5f;
                band.Inner = 0.35f;
                band.Outer = 0.25f;
                band.Rough = 0.6f;
                band.Cut = Mathf.Max(0f, p * 1.6f - 0.75f);
                band.Opacity = 0.95f * Mathf.Clamp01(left * 3f);
                band.Glow = 1.5f;
                band.Order = 2;
                float radius = Mathf.Lerp(0.72f, 0.95f, vary) + 0.12f * p;
                WindPainter.Draw(_pool, _kit, _kit.Coil, band, tone, center + Vector3.up * (Mathf.Lerp(-0.45f, 0.4f, p) + 0.15f * (vary - 0.5f)),
                    Quaternion.Euler(Mathf.Lerp(-16f, 16f, vary), 0f, Mathf.Lerp(18f, -18f, vary)) * Quaternion.Euler(0f, -(age * 330f + 120f * i), 0f), new Vector3(radius, 0.95f, radius));
            }
        }

        /// <summary>
        /// キャッスルインジエアー: 足の後ろの光の翼（骨組み 1 対と、浮いた羽 2 対。WingPainter）と、足もとから立ちのぼる透ける気流。age・left は秒、velocity は動く速さ（m/s）、
        /// now は試合の時刻（秒。散る羽根を放した時刻に使う）。
        /// </summary>
        public void Castle(in WindTone tone, Vector3 center, FootPose[] feet, int facing, float age, float left, Vector2 velocity, float now)
        {
            float open = EaseOut(Mathf.Clamp01(age / 0.5f));
            float fade = Mathf.Clamp01(left * 2.5f);
            _wings.Draw(_pool, _kit, tone, feet, facing, age, left, velocity);
            Scatter(center, facing, age, left, now);
            // 足もとの気流: 平たい渦と、立ちのぼる筋。
            for (int i = 0; i < 2; i++)
            {
                WindVeil swirl = WindVeil.Default;
                swirl.Flow = new Vector4(1f, 1f, 1.4f, 0.2f + 0.5f * i);
                swirl.Haze = 0.3f;
                swirl.Streak = 0.5f;
                swirl.HeadSoft = 0.35f;
                swirl.Opacity = 0.8f * fade;
                WindPainter.Veil(_pool, _kit, _kit.Crescent, swirl, tone, center + Vector3.down * (0.98f + 0.05f * i), Turn(facing, 0f, 76f, -age * 210f + 180f * i), Vector3.one * (0.85f * open));
            }
            for (int i = 0; i < 5; i++)
            {
                float time = age * 1.3f + i * 0.618f;
                float p = Mathf.Repeat(time, 1f);
                float x = Mathf.Sin((Mathf.Floor(time) * 0.618f + i * 0.4f) * 12.9f) * 0.85f;
                Wisp(tone, center + new Vector3(x, Mathf.Lerp(-1.5f, -0.1f, p), i % 2 == 0 ? -0.5f : 0.5f), Vector2.up, 1.6f, 0.16f, p, 0.8f * fade, i * 0.3f);
            }
            if (age < 0.8f)
            {
                float t = age / 0.8f;
                Shockwave(tone, center + Vector3.down * 0.84f, t, 3.4f, facing, 1f, true);
                WindVeil column = WindVeil.Default;
                column.Flow = new Vector4(2f, 1.2f, 2f, 0.5f);
                column.Head = 2f;
                column.Tail = -2f;
                column.Inner = 0.3f;
                column.Outer = 0.6f;
                column.Fresnel = 0.8f;
                column.FresnelPower = 0.9f;
                column.Haze = 0.3f;
                column.Streak = 0.5f;
                column.Cut = t * t;
                float wide = Mathf.Lerp(0.8f, 2.4f, EaseOut(t));
                WindPainter.Veil(_pool, _kit, _kit.Funnel, column, tone, center + Vector3.down * 0.95f, Quaternion.Euler(0f, -age * 800f, 0f), new Vector3(wide, 4.4f, wide));
                WindPainter.Shards(_pool, _kit, tone, center, Quaternion.Euler(0f, 0f, 90f), t, 2.6f, 0.17f, 0.6f, 0.45f, Vector3.up);
            }
        }

        /// <summary>散った羽根を描く（R が終わった後も、撃破された後も、消えるまでその場に残る）。</summary>
        public void Feathers(in WindTone tone, float now) => _feathers.Draw(_pool, _kit, tone, now);

        /// <summary>残っている羽根の数と、1 枚の今の場所（テスト用）。</summary>
        public FeatherTrail Trail => _feathers;

        // 羽根を放す: 開くときに一度に、動いている間は進んだ道のりに沿って、消えるときに翼の形のまま。
        private void Scatter(Vector3 center, int facing, float age, float left, float now)
        {
            float passed = now - _scatteredAt;
            float moved = Vector3.Distance(center, _scatteredFrom);
            float before = _scatteredAge, remaining = _scatteredLeft;
            _scatteredAt = now;
            _scatteredFrom = center;
            _scatteredAge = age;
            _scatteredLeft = left;
            // 止まっている（一時停止）か、時刻が飛んだ（始まり・巻き戻し・リプレイの移動）か、場所が飛んだ（ワープ）ときは放さない。
            if (passed <= 0f || passed > 0.25f || moved > 4f)
            {
                _due = 0f;
                return;
            }
            if (before < BurstAt && age >= BurstAt)
            {
                for (int i = 0; i < 10; i++)
                {
                    float angle = (20f + 14f * i) * Mathf.Deg2Rad;
                    var away = new Vector3(-Mathf.Cos(angle) * facing, Mathf.Sin(angle), 0f);
                    _feathers.Release(now, _wings.PointOn(i % 2, 0.3f) + away * 0.15f, away * Mathf.Lerp(2.2f, 4.2f, Mathf.Repeat(i * 0.618f, 1f)), 0.28f);
                }
            }
            if (remaining > WingPainter.CloseSeconds && left <= WingPainter.CloseSeconds)
            {
                for (int i = 0; i < 12; i++)
                {
                    float t = 0.15f + 0.85f * Mathf.Repeat(i * 0.618f, 1f);
                    float angle = (10f + 13f * i) * Mathf.Deg2Rad;
                    _feathers.Release(now, _wings.PointOn(i % 2, t), new Vector3(-Mathf.Cos(angle) * facing, Mathf.Sin(angle), 0f) * Mathf.Lerp(1.5f, 5.5f, Mathf.Repeat(i * 0.382f, 1f)));
                }
                return;
            }
            if (age < WingPainter.OpenSeconds || left < WingPainter.CloseSeconds)
            {
                return;
            }
            // 0.8 m 進むごと、止まっていても 0.4 秒ごとに 1 枚。
            _due += moved / 0.8f + passed / 0.4f;
            while (_due >= 1f)
            {
                _due -= 1f;
                int step = ++_steps;
                float t = Mathf.Lerp(0.45f, 1f, Mathf.Repeat(step * 0.618f, 1f));
                Vector3 from = _wings.PointOn(step % 2, t);
                _feathers.Release(now, from, new Vector3(-0.35f * facing, 0.45f, 0f) * Mathf.Repeat(step * 0.382f, 1f));
            }
        }

        private const float BurstAt = 0.1f;

        private readonly WingPainter _wings = new WingPainter();
        private readonly FeatherTrail _feathers = new FeatherTrail();
        private Vector3 _scatteredFrom;
        private float _scatteredAt = float.NegativeInfinity;
        private float _scatteredAge;
        private float _scatteredLeft;
        private float _due;
        private int _steps;

        /// <summary>
        /// キャラクター選択で決めたとき（decide の動き）: しゃがむ間に風を集め、跳ぶと同時に巻き上がり、かかえ込みの 1 回転に風の輪が付いて回り、
        /// 着地で広がって、ピースのまわりを抜けていく。frame は動きのコマ（60 = 1 秒）。動きが終わった後も、同じ時計で進めると風が消えていく。
        /// </summary>
        public void Decide(in WindTone tone, Vector3 center, float frame)
        {
            const float jump = 23f;
            const float land = 59f;
            Vector3 feet = center + Vector3.down * 0.86f;
            float gather = Mathf.Clamp01((frame - 3f) / (jump - 3f));
            if (gather > 0f && gather < 1f)
            {
                Gather(tone, center + Vector3.down * 0.35f, gather, 1.25f, 1);
            }
            // 巻き上がるらせんと、足もとの輪。
            Shockwave(tone, feet, (frame - jump) / 26f, 1.5f, 1);
            float rise = (frame - jump) / 30f;
            for (int i = 0; i < 2 && rise > 0f && rise < 1f; i++)
            {
                WindSheet coil = WindSheet.Default;
                coil.Flow = new Vector4(1.4f, 1f, 2.4f, 0.4f * i);
                coil.Head = Mathf.Lerp(0f, 1.25f, EaseOut(rise * 1.7f));
                coil.Tail = Mathf.Lerp(-0.6f, 0.95f, rise);
                coil.Inner = 0.35f;
                coil.Outer = 0.2f;
                coil.Cut = rise * rise;
                coil.Shine = 0.5f;
                coil.Order = 2;
                float wide = Mathf.Lerp(0.75f, 1.35f, EaseOut(rise));
                WindPainter.Draw(_pool, _kit, _kit.RisingCoil, coil, tone, feet, Quaternion.Euler(0f, -frame * 15f + 180f * i, 0f), new Vector3(wide, 2.5f, wide));
            }
            WindPainter.Shards(_pool, _kit, tone, center, Quaternion.Euler(0f, 0f, 90f), (frame - jump) / 40f, 1.5f, 0.1f, 0.4f, 0.4f, Vector3.up * 0.8f);

            // 回る体と一緒に、縦の輪が 1 回転する（体の向きに合わせて少し開き、手前と奥を通る）。
            float air = Mathf.Clamp01((frame - jump) / (land - jump));
            if (frame > jump && frame < land + 10f)
            {
                Vector3 body = center + Vector3.up * (0.6f * Mathf.Sin(Mathf.PI * air) - 0.05f);
                float out01 = Mathf.Clamp01((frame - land + 4f) / 14f);
                for (int i = 0; i < 3; i++)
                {
                    WindSheet arc = WindSheet.Default;
                    bool thin = i == 1;
                    arc.Flow = new Vector4(0.9f, thin ? 1f : 2.2f, 1.8f, 0.31f * i);
                    arc.Head = 1.18f;
                    arc.Tail = -0.2f;
                    arc.TailSoft = 0.6f;
                    arc.Inner = 0.6f;
                    arc.Cut = Mathf.Max(out01, 0.7f * (1f - Mathf.Clamp01((frame - jump) / 8f)));
                    arc.Shine = 0.5f;
                    arc.Order = thin ? 4 : 1;
                    float size = (thin ? 1.06f : 0.92f - 0.05f * i) * Mathf.Lerp(0.7f, 1f, Mathf.Clamp01((frame - jump) / 10f)) * (1f + 0.25f * out01);
                    Quaternion plane = Quaternion.AngleAxis(-12f + 10f * i, Vector3.forward) * Quaternion.AngleAxis(52f + 9f * i, Vector3.up);
                    WindPainter.Draw(_pool, _kit, thin ? _kit.ThinCrescent : _kit.Crescent, arc, tone, body, plane * Quaternion.AngleAxis(air * 470f + 130f * i, Vector3.forward), Vector3.one * size);
                }
            }
            // 着地: 輪が広がり、かけらが舞い、残りの風が腰から下のまわりを抜けていく（ピースと顔にはかけない）。
            Shockwave(tone, feet, (frame - land) / 30f, 1.7f, 1);
            WindPainter.Shards(_pool, _kit, tone, feet + Vector3.up * 0.15f, Quaternion.Euler(0f, 0f, 90f), (frame - land) / 46f, 1.5f, 0.1f, 0.5f, 0.35f, Vector3.up * 0.5f);
            float leave = (frame - land) / 62f;
            for (int i = 0; i < 2 && leave > 0f && leave < 1f; i++)
            {
                WindSheet band = WindSheet.Default;
                band.Flow = new Vector4(1f, 1f, 1.4f, 0.45f * i);
                band.Head = Mathf.Lerp(0.1f, 1.3f, EaseOut(leave * 1.3f));
                band.Tail = Mathf.Lerp(-0.6f, 0.9f, leave);
                band.TailSoft = 0.5f;
                band.Inner = 0.35f;
                band.Outer = 0.25f;
                band.Cut = leave * leave;
                band.Order = 2;
                float wide = 0.78f + 0.1f * i + 0.35f * leave;
                WindPainter.Draw(_pool, _kit, _kit.Coil, band, tone, center + Vector3.up * (Mathf.Lerp(-0.62f, -0.12f, leave) - 0.1f * i),
                    Quaternion.Euler(-10f + 16f * i, 0f, 12f - 22f * i) * Quaternion.Euler(0f, -frame * 5f + 180f * i, 0f), new Vector3(wide, 0.9f, wide));
            }
        }

        /// <summary>足もとに広がる輪（t は 0 → 1）。奥行きをつけて寝かせる。soft なら、背景が透ける風で描く。</summary>
        public void Shockwave(in WindTone tone, Vector3 point, float t, float radius, int facing, float strength = 1f, bool soft = false)
        {
            if (t <= 0f || t >= 1f)
            {
                return;
            }
            float grow = EaseOut(t);
            if (soft)
            {
                WindVeil haze = WindVeil.Default;
                haze.Flow = new Vector4(3f, 0.7f, 0.8f, 0.3f);
                haze.Head = 2f;
                haze.Tail = -2f;
                haze.Inner = 0.75f;
                haze.Outer = 0.25f;
                haze.Haze = 0.4f;
                haze.Streak = 0.55f;
                haze.Cut = t * t;
                haze.Opacity = strength;
                // 奥行きは控えめにする（床の手前の縁からはみ出すと、輪が床の側面に写って見える）。
                float spread = radius * Mathf.Lerp(0.25f, 1f, grow);
                WindPainter.Veil(_pool, _kit, _kit.Ring, haze, tone, point, Turn(facing, 0f, 77f), new Vector3(spread, spread * 0.62f, spread));
                haze.Flow = new Vector4(3f, 0.8f, 1.1f, 0.8f);
                haze.Inner = 0.05f;
                haze.Outer = 0.95f;
                haze.Fresnel = 0.6f;
                haze.FresnelPower = 0.8f;
                haze.Opacity = 0.7f * strength;
                float around = radius * Mathf.Lerp(0.3f, 0.92f, grow);
                WindPainter.Veil(_pool, _kit, _kit.Funnel, haze, tone, point, Quaternion.Euler(0f, -200f * t, 0f), new Vector3(around, 0.9f * Mathf.Sin(Mathf.PI * Mathf.Sqrt(t)), around));
                return;
            }
            WindSheet ring = WindSheet.Default;
            ring.Flow = new Vector4(3f, 1f, 1.2f, 0.3f);
            ring.Head = 2f;
            ring.Tail = -2f;
            ring.Inner = 0.85f;
            ring.Outer = 0.08f;
            ring.Rough = 0.95f;
            ring.Rim = 0.25f;
            ring.Shine = 0.7f;
            ring.Cut = t * t;
            ring.Opacity = strength;
            ring.Order = 1;
            Quaternion flat = Turn(facing, 0f, 77f);
            WindPainter.Draw(_pool, _kit, _kit.Ring, ring, tone, point, flat, Vector3.one * (radius * Mathf.Lerp(0.25f, 1f, grow)));
            // 輪から立ち上がる風の壁（低い筒）。
            WindSheet wall = ring;
            wall.Flow = new Vector4(3f, 1f, 1.6f, 0.8f);
            wall.Inner = 0.02f;
            wall.Outer = 0.85f;
            wall.Rim = 0f;
            wall.Fresnel = 0.5f;
            wall.Opacity = 0.8f * strength;
            float wide = radius * Mathf.Lerp(0.3f, 0.92f, grow);
            WindPainter.Draw(_pool, _kit, _kit.Funnel, wall, tone, point, Quaternion.Euler(0f, -200f * t, 0f), new Vector3(wide, 0.9f * Mathf.Sin(Mathf.PI * Mathf.Sqrt(t)), wide));
        }

        // ---------------------------------------------------------------- 置かれた物

        /// <summary>突風: 進む向きに立った風の刃と、それを追う渦。age は秒、life は消えるまでの割合（0 → 1）、half は半分の幅。</summary>
        public static void Gust(VfxPool pool, VfxKit kit, in WindTone tone, Vector3 position, Vector2 direction, float age, float life, float half)
        {
            int facing = direction.x < 0f ? -1 : 1;
            float degrees = Mathf.Atan2(direction.y, direction.x * facing) * Mathf.Rad2Deg;
            float open = EaseOut(Mathf.Clamp01(age / 0.12f));
            float cut = Mathf.Clamp01((life - 0.72f) / 0.28f);
            for (int i = 0; i < 3; i++)
            {
                WindSheet blade = WindSheet.Default;
                blade.Flow = new Vector4(0.8f, 1f, 2.4f, 0.27f * i);
                blade.Head = 1.25f;
                blade.TailSoft = 0.25f;
                blade.Rough = 0.7f + 0.15f * i;
                blade.Cut = Mathf.Max(cut, 0.16f * i);
                blade.Opacity = 1f - 0.12f * i;
                blade.Shine = 0.45f;
                blade.Thin = 0.5f;
                blade.Order = 3 - i;
                float size = half * (1.18f - 0.16f * i) * Mathf.Lerp(0.5f, 1f, open);
                // いちばん前の刃の先を、突風が触れる範囲の前の端（真ん中から 0.6m）にそろえる。
                Vector2 back = direction * (0.6f - size - 0.55f * i);
                WindPainter.Draw(pool, kit, i == 1 ? kit.ThinCrescent : kit.Blade, blade, tone, position + new Vector3(back.x, back.y, -0.3f + 0.1f * i),
                    Turn(facing, degrees, 0f), new Vector3(size * facing, size, size));
            }
            // 刃の後ろの渦（軸は進む向き）。
            Quaternion along = Quaternion.AngleAxis((degrees + 90f) * facing, Vector3.forward);
            for (int i = 0; i < 2; i++)
            {
                WindSheet coil = WindSheet.Default;
                coil.Flow = new Vector4(1.4f, 1f, 2.6f, 0.4f * i);
                coil.Inner = 0.35f;
                coil.Outer = 0.2f;
                coil.Rough = 0.7f;
                coil.Cut = Mathf.Max(cut, 0.1f);
                coil.Order = 1;
                Vector2 back = direction * (-1.35f * open);
                WindPainter.Draw(pool, kit, kit.Coil, coil, tone, position + new Vector3(back.x, back.y, 0f), along * Quaternion.Euler(0f, -age * 1500f + 180f * i, 0f),
                    new Vector3(half * 0.72f, 2.4f * open, half * 0.72f));
            }
        }

        /// <summary>
        /// 風の帯（スカイロケット）: 帯いっぱいの淡いもやと、その中を流れる細い筋、両側の境目のやわらかい線、向きを示す「∧」の波、付け根の輪。
        /// どれも背景が透ける（ユーザーの要望、2026-12-25）。境目の線は判定の端なので、いつも見える濃さを残す。age・left は秒。
        /// </summary>
        public static void Stream(VfxPool pool, VfxKit kit, in WindTone tone, Vector3 origin, Vector2 direction, float length, float half, float age, float left, float seed)
        {
            int facing = direction.x < 0f ? -1 : 1;
            float degrees = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;
            Quaternion turn = Quaternion.AngleAxis(degrees, Vector3.forward);
            var along = new Vector3(direction.x, direction.y, 0f);
            var side = new Vector3(-direction.y, direction.x, 0f);
            float open = EaseOut(Mathf.Clamp01(age / 0.35f));
            float fade = Mathf.Clamp01(left / 0.6f);
            float reach = length * open;
            Vector3 middle = origin + along * (reach * 0.5f);

            // 帯の中の空気: 幅いっぱいの淡いもやと筋を、奥行きと速さを変えて 3 枚。
            for (int i = 0; i < 3; i++)
            {
                WindVeil air = WindVeil.Default;
                air.Flow = new Vector4(length / (7f - i), 0.8f + 0.25f * i, 0.9f + 0.45f * i, seed + 0.37f * i);
                air.HeadSoft = 0.45f;
                air.TailSoft = 0.12f;
                air.Tail = -0.04f;
                air.Inner = air.Outer = 0.32f;
                air.Haze = i == 0 ? 0.24f : 0.06f;
                air.Streak = i == 0 ? 0.12f : 0.34f;
                air.Line = i == 0 ? 0f : 0.42f;
                air.Body = 0.65f;
                air.Opacity = fade;
                air.Order = 0;
                WindPainter.Veil(pool, kit, kit.Strip, air, tone, middle + Vector3.forward * (0.6f - 0.55f * i), turn, new Vector3(reach, half * (2f - 0.12f * i), 1f));
            }
            // 境目の線（判定の端）。
            for (int s = -1; s <= 1; s += 2)
            {
                WindVeil edge = WindVeil.Default;
                edge.Flow = new Vector4(length / 7f, 0.35f, 1.3f, seed + 0.4f * s);
                edge.Head = 1.05f;
                edge.HeadSoft = 0.4f;
                edge.Tail = -0.04f;
                edge.TailSoft = 0.12f;
                edge.Inner = edge.Outer = 0.5f;
                edge.Haze = 0.75f;
                edge.Streak = 0.35f;
                edge.Line = 0.3f;
                edge.Opacity = 0.62f * fade;
                edge.Order = 1;
                WindPainter.Veil(pool, kit, kit.Strip, edge, tone, middle + side * (s * half), turn, new Vector3(reach, 0.24f, 1f));
            }
            // 中を先へ走る細い筋。
            for (int i = 0; i < 6; i++)
            {
                float speed = 0.95f + 0.3f * Mathf.Repeat(i * 0.618f, 1f);
                float time = age * speed + i * 0.618f + seed;
                float p = Mathf.Repeat(time, 1f);
                float lane = Mathf.Repeat((Mathf.Floor(time) + i) * 0.618f, 1f) * 2f - 1f;
                float width = i % 3 == 0 ? 0.6f : 0.26f;
                WindVeil line = WindVeil.Default;
                line.Flow = new Vector4(1f, 0.5f, 0.9f, 0.19f * i);
                line.Head = Mathf.Lerp(0f, 1.5f, p);
                line.HeadSoft = 0.3f;
                line.Tail = Mathf.Lerp(-0.7f, 0.8f, p);
                line.TailSoft = 0.6f;
                line.Inner = line.Outer = 0.5f;
                line.Haze = 0.3f;
                line.Streak = 0.5f;
                line.Opacity = 0.7f * fade;
                line.Order = 1;
                WindPainter.Veil(pool, kit, kit.Strip, line, tone, middle + side * (lane * (half - width * 0.5f)) + Vector3.forward * (0.5f - 0.2f * i), turn, new Vector3(reach, width, 1f));
            }
            // 向きを示す「∧」（浅い弧）が、等間隔で先へ進む。
            const float gap = 3.6f;
            int count = Mathf.CeilToInt(length / gap);
            for (int i = 0; i < count; i++)
            {
                float d = Mathf.Repeat(age * 8f + i * gap, count * gap);
                if (d > reach - 0.3f)
                {
                    continue;
                }
                WindVeil wave = WindVeil.Default;
                wave.Flow = new Vector4(0.5f, 0.4f, 0.4f, 0.3f * i);
                wave.HeadSoft = wave.TailSoft = 0.45f;
                wave.Inner = wave.Outer = 0.5f;
                wave.Haze = 0.6f;
                wave.Streak = 0.3f;
                wave.Line = 0f;
                wave.Opacity = 0.62f * Mathf.Clamp01(d / 1.2f) * Mathf.Clamp01((reach - 0.3f - d) / 1.8f) * fade;
                wave.Order = 2;
                WindPainter.Veil(pool, kit, kit.ThinCrescent, wave, tone, origin + along * (d - half * 0.35f), turn, new Vector3(half * 0.55f, half * 0.98f, 1f));
            }
            // 付け根の輪（帯の向きに立てて、奥行きをつける）。
            for (int i = 0; i < 2; i++)
            {
                WindVeil ring = WindVeil.Default;
                ring.Flow = new Vector4(2f, 0.6f, 1f, 0.5f * i);
                ring.Head = 2f;
                ring.Tail = -2f;
                ring.Inner = 0.6f;
                ring.Outer = 0.3f;
                ring.Haze = 0.45f;
                ring.Streak = 0.5f;
                ring.Opacity = 0.8f * fade;
                ring.Order = 2;
                float size = half * (1.02f - 0.35f * i) * open;
                Quaternion tilt = turn * Quaternion.AngleAxis(74f * facing, Vector3.up) * Quaternion.AngleAxis(age * (i == 0 ? 160f : -220f), Vector3.forward);
                WindPainter.Veil(pool, kit, kit.Ring, ring, tone, origin + along * (0.12f + 0.3f * i), tilt, Vector3.one * size);
            }
            if (age < 0.5f)
            {
                WindPainter.Shards(pool, kit, tone, origin, turn, age / 0.5f, 3.2f, 0.16f, 0.3f, 0.9f, Vector3.zero);
            }
        }

        // ---------------------------------------------------------------- 部品

        // 三日月 1 枚の一生: 先が走って開き（open）、少し見せて、尾からちぎれて消える（life まで）。その間も軌道の向きへ sweep 度だけ回り続ける。
        private void Slash(Mesh mesh, Cast cast, float clock, float start, float open, float life, Vector2 offset, Quaternion turn, Vector3 scale, float sweep, float opacity = 1f)
        {
            float t = clock - start;
            if (t <= 0f || t >= life || (cast.EndedAt >= 0f && cast.EndedAt < start))
            {
                return;
            }
            float opening = EaseOut(t / open);
            float fading = Mathf.Clamp01((t - open) / (life - open));
            bool thin = mesh == _kit.ThinCrescent;
            bool blade = mesh == _kit.Blade;
            WindSheet sheet = WindSheet.Default;
            sheet.Flow = new Vector4(thin ? 0.7f : blade ? 0.6f : 0.95f, thin ? 1f : 2.4f, 1.8f, start * 0.137f);
            sheet.Head = Mathf.Lerp(0f, 1.18f, opening);
            sheet.HeadSoft = Mathf.Lerp(0.02f, 0.10f, fading);
            sheet.Tail = Mathf.Lerp(-0.45f, 0.62f, fading * fading);
            sheet.TailSoft = 0.42f;
            sheet.Rough = thin ? 0.4f : 0.98f;
            sheet.Inner = thin ? 0.5f : 0.62f;
            sheet.Outer = thin ? 0.4f : 0.05f;
            sheet.Cut = Mathf.Pow(fading, 1.7f);
            sheet.Opacity = opacity;
            sheet.Glow = thin ? 2f : 1.8f;
            // 開いた瞬間は全体が白く光り、すぐに本来の色へ落ち着く。
            float flash = 1f - Mathf.Clamp01((t - open * 0.5f) / 4f);
            sheet.Shine = Mathf.Lerp(0.6f, 0.34f, flash);
            sheet.Thin = Mathf.Lerp(0.34f, 0.75f, flash);
            sheet.Order = thin ? 4 : 3;
            Vector3 size = scale * (0.92f + 0.08f * opening + 0.08f * fading);
            size.x *= cast.Facing;
            WindPainter.Draw(_pool, _kit, mesh, sheet, cast.Tone, At(cast, offset.x, offset.y), turn * Quaternion.AngleAxis(sweep * (opening * 0.5f + fading) * cast.Facing, Vector3.forward), size);
        }

        // 向き along へ伸びて消える細い筋（t は 0 → 1）。advance は進む距離（m）。
        private void Streak(Cast cast, float t, Vector2 from, Vector2 along, float length, float width, float advance, float seed, float depth = -0.35f)
        {
            if (t <= 0f || t >= 1f)
            {
                return;
            }
            Vector2 at = from + along * (advance * EaseOut(t));
            Streak(cast.Tone, At(cast, at.x, at.y) + Vector3.forward * depth, new Vector2(along.x * cast.Facing, along.y), length, width, t, 1f, seed);
        }

        private void Streak(in WindTone tone, Vector3 center, Vector2 along, float length, float width, float t, float opacity, float seed)
        {
            WindSheet line = WindSheet.Default;
            line.Flow = new Vector4(0.8f, 0.6f, 1.6f, seed);
            line.Head = Mathf.Lerp(0.2f, 1.3f, EaseOut(t));
            line.HeadSoft = 0.25f;
            line.Tail = Mathf.Lerp(-0.4f, 0.7f, t);
            line.TailSoft = 0.5f;
            line.Inner = 0.5f;
            line.Outer = 0.45f;
            line.Rough = 0.55f;
            line.Cut = Mathf.Clamp01(t * 1.8f - 0.8f);
            line.Opacity = opacity;
            line.Glow = 1.6f;
            line.Shine = 0.78f;
            line.Order = 2;
            WindPainter.Draw(_pool, _kit, _kit.Strip, line, tone, center, Quaternion.AngleAxis(Mathf.Atan2(along.y, along.x) * Mathf.Rad2Deg, Vector3.forward), new Vector3(length, width, 1f));
        }

        // 背景が透ける筋（Streak のやわらかい版）。
        private void Wisp(Cast cast, float t, Vector2 from, Vector2 along, float length, float width, float advance, float opacity, float seed, float depth = -0.35f)
        {
            if (t <= 0f || t >= 1f)
            {
                return;
            }
            Vector2 at = from + along * (advance * EaseOut(t));
            Wisp(cast.Tone, At(cast, at.x, at.y) + Vector3.forward * depth, new Vector2(along.x * cast.Facing, along.y), length, width, t, opacity, seed);
        }

        private void Wisp(in WindTone tone, Vector3 center, Vector2 along, float length, float width, float t, float opacity, float seed)
        {
            WindVeil line = WindVeil.Default;
            line.Flow = new Vector4(0.7f, 0.45f, 1.2f, seed);
            line.Head = Mathf.Lerp(0.2f, 1.4f, EaseOut(t));
            line.HeadSoft = 0.35f;
            line.Tail = Mathf.Lerp(-0.4f, 0.7f, t);
            line.TailSoft = 0.6f;
            line.Inner = line.Outer = 0.5f;
            line.Haze = 0.4f;
            line.Streak = 0.5f;
            line.Cut = Mathf.Clamp01(t * 1.8f - 0.8f);
            line.Opacity = opacity;
            line.Glow = 1.4f;
            line.Order = 2;
            WindPainter.Veil(_pool, _kit, _kit.Strip, line, tone, center, Quaternion.AngleAxis(Mathf.Atan2(along.y, along.x) * Mathf.Rad2Deg, Vector3.forward), new Vector3(length, width, 1f));
        }

        // 走る体の後ろへ流れ続ける、背景が透ける帯。先（u = 1）が体の側。
        private void Ribbon(Cast cast, Vector2 head, float length, float width, float close, float seed, float opacity)
        {
            WindVeil band = WindVeil.Default;
            band.Flow = new Vector4(Mathf.Max(0.5f, length / 4f), 0.5f, -2.6f, seed);
            band.Head = 1.1f;
            band.HeadSoft = 0.4f;
            band.Tail = Mathf.Lerp(-0.05f, 0.8f, close);
            band.TailSoft = 0.85f;
            band.Inner = band.Outer = 0.5f;
            band.Haze = 0.26f;
            band.Streak = 0.6f;
            band.Line = 0.8f;
            band.Cut = close;
            band.Opacity = opacity;
            band.Order = 1;
            WindPainter.Veil(_pool, _kit, _kit.Strip, band, cast.Tone, At(cast, head.x - length * 0.5f, head.y) + Vector3.back * (0.25f * Mathf.Sin(seed * 40f)), Turn(cast.Facing, 0f, 0f),
                new Vector3(length * cast.Facing, width, 1f));
        }

        // 体の真ん中から（右を向いたときの）(x, y) の所。
        private static Vector3 At(Cast cast, float x, float y)
        {
            return cast.Center + new Vector3(x * cast.Facing, y, 0f);
        }

        /// <summary>画面の中で degrees だけ傾け、奥へ lay 度寝かせ、面の中で spin 度回す。左向きなら裏返した形に合わせる（大きさの X は呼ぶ側で負にする）。</summary>
        private static Quaternion Turn(int facing, float degrees, float lay, float spin = 0f)
        {
            return Quaternion.AngleAxis(degrees * facing, Vector3.forward) * Quaternion.AngleAxis(lay, Vector3.right) * Quaternion.AngleAxis(spin * facing, Vector3.forward);
        }

        private static Vector2 Direction(float degrees)
        {
            return new Vector2(Mathf.Cos(degrees * Mathf.Deg2Rad), Mathf.Sin(degrees * Mathf.Deg2Rad));
        }

        private static float Life(float clock, float start, float length) => (clock - start) / length;

        private static float EaseOut(float t)
        {
            float left = 1f - Mathf.Clamp01(t);
            return 1f - left * left * left;
        }
    }
}
