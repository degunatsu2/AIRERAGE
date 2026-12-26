using System;
using System.Collections.Generic;
using Airerage.Core.Combat;
using Airerage.Core.Common;
using Airerage.Core.Economy;
using Airerage.Core.Simulation;
using Airerage.Runtime.Audio;
using Airerage.Runtime.Settings;
using Airerage.Runtime.Simulation;
using Airerage.Runtime.UI;
using Airerage.Runtime.UI.Shapes;
using UnityEngine;

namespace Airerage.Runtime.Presentation
{
    /// <summary>
    /// 試合の中の大きな瞬間を見つけて、図形の演出を出す（docs/15 6.80）。状態を読むだけ。
    /// - 撃破（KnockoutAct）: 場所は、ステージの外へ出た所が画面に映っていればそこ、映っていなければ、その方向の画面の端。向きは、飛んでいった向きの逆
    ///   （画面の内側）。
    /// - FATAL: 当たった瞬間の数コマだけ、画面を 2 色の平らな絵にする（ScreenShockwaves.Impact。空気の塊と色収差は、その後に広がる）。
    /// - 復帰（RespawnAct）: 出現位置に光の柱が降りて開く。音も鳴らす。
    /// - 命中とジャストガード（HitAct）: 当たった所の、キャラクターのすぐ後ろ（ActBackdrop）に星を出す。ヒットストップの間は溜め、動き出した瞬間に解放する
    ///   （止まる長さは状態から読むので、試合の後のスローの再生でもずれない）。キャラクターの表示が持つ簡単な火花は出さない。
    /// - コインを拾った（CoinAct）: コインのあった場所できらめく。
    /// 画面全体の絵は、この PC で操作している人が 1 人だけで、その人が当てた・受けたときだけ出す（ほかの人どうしの出来事で、操作している人の画面を
    /// 隠さない）。続けて出しすぎない（FullInterval・AfterFatal。1 秒に 3 回を超えて点滅させない）。
    /// </summary>
    public sealed class BattleActs
    {
        // 続けて画面全体の絵を出さない秒数（光の点滅を続けない）。FATAL の後の撃破だけは、AfterFatal 秒空いていれば出す。
        private const float FullInterval = 1.2f;
        private const float AfterFatal = 0.4f;
        // 同じ人の撃破を、これより短い間には 2 回出さない（巻き戻しで撃破が取り消されて、もう一度起きたとき）。
        private const float SameInterval = 1f;
        // 1 フレームにこれより多く進んだ（戻った）ら、試合の場面が変わったとみなす（ティック）。
        private const int MaxTickStep = 30;
        // 同時に出しておく命中・コインの数（多いときは古い方から消す）。
        private const int MaxHits = 24;
        private const int MaxPicks = 40;
        // 飛ばす速さ（m/s）が、これで弱い絵・これで強い絵。
        private const float WeakSpeed = 8f;
        private const float StrongSpeed = 30f;
        // これより強い命中は、吹き飛び始めに音を鳴らす（20 m/s。HeavyHit の音と同じ速さから）。
        private const float LaunchPower = 0.545f;
        // 当てた人がこれより近ければ、当たった所を 2 人の間に寄せる（投射物は、飛んできた側）。
        private const float ContactRange = 6f;
        // 消えたコインを「拾われた」とみなす、所持コインの増えた人までの距離（m）と、同じコインを 2 回出さない秒数。
        private const float PickRange = 3.2f;
        private const float SamePickSeconds = 0.6f;

        private readonly ISimulationFeed _feed;
        private readonly ILocalAimSource _local;
        private readonly ActLayer _layer;
        private readonly ActBackdrop _behind;
        private readonly Action<ShapeBrush, float> _paint;
        private readonly Action<ShapeBrush, float> _paintBehind;
        private readonly KnockoutAct _act = new KnockoutAct();
        private readonly RespawnAct _respawn = new RespawnAct();
        private readonly List<Item> _items = new List<Item>();
        private readonly List<Item> _returns = new List<Item>();
        private readonly List<HitItem> _hits = new List<HitItem>();
        private readonly List<PickItem> _picks = new List<PickItem>();
        private readonly Dictionary<int, FieldCoin> _coins = new Dictionary<int, FieldCoin>();
        private readonly List<int> _goneCoins = new List<int>();
        private readonly List<int> _gainers = new List<int>();
        private readonly GameAudio _audio;
        private Seen[] _seen = Array.Empty<Seen>();
        private int _lastTick = -1;
        private bool _replay;
        private float _lastFullAt = float.NegativeInfinity;
        private bool _lastFullWasFatal;

        private struct Item
        {
            public Vector2 At;
            // 撃破: 演出の向き。復帰: 使わない。
            public Vector2 Inward;
            // 復帰: 場所（世界の座標。カメラが動いてもその場所に出し続ける）。
            public Vector3 World;
            public float Born;
            public int Seed;
            public Color Color;
            public bool Full;
        }

        // 命中 1 つ。
        private struct HitItem
        {
            public Vector3 World;
            public Vector2 Way;
            public int Victim;
            public int DamagedTick;
            public float Born;
            // ヒットストップの長さ（秒）と、動き出した時刻（まだなら負）。
            public float Stop;
            public float ReleasedAt;
            public float Power;
            public int Seed;
            public Color Color;
            public bool Parry;
        }

        private struct PickItem
        {
            public Vector3 World;
            public int Id;
            public int Value;
            public float Born;
        }

        private struct Seen
        {
            public int DamagedTick;
            public int Guarded;
            public int Hazards;
            public int JustGuards;
            public int Held;
            public int Falls;
            public int Fatals;
            public bool Waiting;
            public int Attacker;
            public Vector3 Position;
            public Vector2 Velocity;
            public float ShownAt;
        }

        public BattleActs(Component owner, ISimulationFeed feed, ILocalAimSource local, GameAudio audio)
        {
            _feed = feed;
            _local = local;
            _audio = audio;
            _layer = ActLayer.Create(owner, "BattleActs", ActOrder.Battle);
            _behind = ActBackdrop.Create(owner, "BattleActsBehind");
            _paint = Paint;
            _paintBehind = PaintHits;
        }

        /// <summary>これまでに出した撃破の数と、そのうち画面全体の絵を出した数（テスト用）。</summary>
        public int Played { get; private set; }
        public int PlayedFull { get; private set; }

        /// <summary>これまでに出した FATAL の画面全体の絵の数と、復帰の数（テスト用）。</summary>
        public int FatalPictures { get; private set; }
        public int Returns { get; private set; }

        /// <summary>これまでに出した命中・ジャストガード・コインの獲得の数（テスト用）。</summary>
        public int Hits { get; private set; }
        public int Parries { get; private set; }
        public int Picks { get; private set; }

        /// <summary>今出している数（テスト用）。</summary>
        public int Active => _items.Count + _returns.Count + _hits.Count + _picks.Count;

        /// <summary>毎フレーム呼ぶ。allowed でない間は新しく出さない（出ている分は最後まで見せる）。</summary>
        public void Update(Camera camera, bool allowed)
        {
            Watch(camera, allowed);
            float now = Time.unscaledTime;
            for (int i = _items.Count - 1; i >= 0; i--)
            {
                if (now - _items[i].Born >= KnockoutAct.Seconds)
                {
                    _items.RemoveAt(i);
                }
            }
            for (int i = _returns.Count - 1; i >= 0; i--)
            {
                if (now - _returns[i].Born >= RespawnAct.Seconds)
                {
                    _returns.RemoveAt(i);
                }
            }
            for (int i = _hits.Count - 1; i >= 0; i--)
            {
                HitItem hit = _hits[i];
                if (hit.Parry ? now - hit.Born >= HitAct.ParrySeconds : hit.ReleasedAt >= 0f && now - hit.ReleasedAt >= HitAct.Release)
                {
                    _hits.RemoveAt(i);
                }
            }
            for (int i = _picks.Count - 1; i >= 0; i--)
            {
                // 同じコインを 2 回出さないように、消えた後もしばらく覚えておく。
                if (now - _picks[i].Born >= Mathf.Max(SamePickSeconds, CoinAct.PickSecondsOf(_picks[i].Value)))
                {
                    _picks.RemoveAt(i);
                }
            }
            if (Active > 0)
            {
                _camera = camera;
                _act.Flash = AccessibilitySettings.Current.Flash01;
                _act.Bars = HudFade.InBand(new Vector2(Screen.width * 0.5f, Screen.height - 2f)) ? ReplayAct.Band : 0f;
                foreach (Item item in _items)
                {
                    // 「KO!」が読める間は、円形ゲージの名前（WIRE CANCEL など）を重ねない。
                    if (_act.TryGetWord(ActLayer.ScreenWidth, item.At, item.Inward, now - item.Born, out Rect word))
                    {
                        float unit = Screen.height / ShapeGraphic.Height;
                        var corner = new Vector2(Screen.width * 0.5f + word.x * unit, Screen.height * 0.5f - word.yMax * unit);
                        HeadLabels.TakeSign(this, new Rect(corner, word.size * unit), item.Seed);
                    }
                }
                if (_items.Count + _returns.Count + _picks.Count > 0)
                {
                    _layer.Draw(_paint);
                }
                if (_hits.Count > 0)
                {
                    _behind.Draw(camera, _paintBehind);
                }
            }
        }

        private Camera _camera;

        private void Paint(ShapeBrush b, float width)
        {
            float now = Time.unscaledTime;
            foreach (PickItem item in _picks)
            {
                if (TryPlace(item.World, out Vector2 at, out float metre))
                {
                    CoinAct.PaintPick(b, at, metre, now - item.Born, item.Value, item.Id);
                }
            }
            foreach (Item item in _returns)
            {
                if (TryPlace(item.World, out Vector2 at, out float metre))
                {
                    _respawn.Paint(b, at, metre, now - item.Born, item.Seed, item.Color);
                }
            }
            foreach (Item item in _items)
            {
                _act.Paint(b, width, item.At, item.Inward, now - item.Born, item.Seed, item.Color, item.Full);
            }
        }

        private void PaintHits(ShapeBrush b, float width)
        {
            float now = Time.unscaledTime;
            foreach (HitItem hit in _hits)
            {
                if (!TryPlace(hit.World, out Vector2 at, out float metre))
                {
                    continue;
                }
                float age = now - hit.Born;
                if (hit.Parry)
                {
                    HitAct.PaintParry(b, at, metre, age, hit.Way, hit.Seed, hit.Color);
                    continue;
                }
                float hold = hit.ReleasedAt >= 0f ? hit.ReleasedAt - hit.Born : Mathf.Max(hit.Stop, age + 0.001f);
                HitAct.Paint(b, at, metre, age, hold, hit.Way, hit.Power, hit.Seed, hit.Color);
            }
        }

        // 世界の点の、描く座標と、そこでの 1m の大きさ（画面の中のキャラクターの大きさに合わせる）。カメラの後ろなら false。
        private bool TryPlace(Vector3 world, out Vector2 at, out float metre)
        {
            at = Vector2.zero;
            metre = 0f;
            Vector3 screen = _camera != null ? _camera.WorldToScreenPoint(world) : Vector3.zero;
            if (screen.z <= 0f)
            {
                return false;
            }
            at = ActLayer.FromScreen(screen);
            metre = Mathf.Abs(ActLayer.FromScreen(_camera.WorldToScreenPoint(world + _camera.transform.up)).y - at.y);
            return true;
        }

        private void Watch(Camera camera, bool allowed)
        {
            int count = _feed.CharacterCount;
            int tick = _feed.CurrentTick;
            bool replay = InstantReplay.ShowingOn(_feed);
            bool jumped = _lastTick >= 0 && Mathf.Abs(tick - _lastTick) > MaxTickStep;
            _lastTick = tick;
            if (_seen.Length != count || jumped || replay != _replay)
            {
                _replay = replay;
                _hits.Clear();
                _picks.Clear();
                RememberCoins();
                _seen = new Seen[count];
                for (int i = 0; i < count; i++)
                {
                    _seen[i].ShownAt = float.NegativeInfinity;
                    Remember(i, _feed.GetState(i));
                    CharacterView view = _feed.ViewOf(i);
                    if (view != null)
                    {
                        // 命中の火花は、こちらの絵にする。
                        view.HidesHitSpark = true;
                    }
                }
                return;
            }
            ReleaseHits();
            WatchCoins(allowed);
            for (int i = 0; i < count; i++)
            {
                CharacterState state = _feed.GetState(i);
                if (allowed && camera != null)
                {
                    if (state.Combat.Falls > _seen[i].Falls && Time.unscaledTime - _seen[i].ShownAt > SameInterval)
                    {
                        Play(camera, i);
                    }
                    if (state.Combat.FatalHitCount > _seen[i].Fatals)
                    {
                        PlayFatal(i, state);
                    }
                    WatchHit(i, state);
                    if (_seen[i].Waiting && !state.Combat.IsWaitingToRespawn && !state.Combat.HasLeft && !state.Combat.Eliminated)
                    {
                        PlayReturn(i, state);
                    }
                }
                Remember(i, state);
            }
        }

        private void Remember(int index, in CharacterState state)
        {
            _seen[index].Falls = state.Combat.Falls;
            _seen[index].Fatals = state.Combat.FatalHitCount;
            _seen[index].Waiting = state.Combat.IsWaitingToRespawn;
            _seen[index].DamagedTick = state.Combat.LastDamagedTick;
            _seen[index].Guarded = state.Combat.GuardedCount;
            _seen[index].Hazards = state.Combat.HazardHitCount;
            _seen[index].JustGuards = state.Combat.JustGuardCount;
            _seen[index].Held = state.Coins.Held;
            if (state.Combat.IsWaitingToRespawn)
            {
                return;
            }
            _seen[index].Attacker = state.Combat.HasLastAttacker ? state.Combat.LastAttacker : -1;
            _seen[index].Position = new Vector3(state.Position.X, state.Position.Y, state.Position.Z);
            _seen[index].Velocity = new Vector2(state.Velocity.X, state.Velocity.Y);
        }

        // 命中・ステージの危険・ジャストガード（音の CombatSoundEvents と同じ見分け方）。
        private void WatchHit(int index, in CharacterState state)
        {
            CombatState c = state.Combat;
            // 透明の間は、居場所が分かる光を出さない。
            if (c.InvisibleTicksLeft > 0 || state.Combat.IsWaitingToRespawn)
            {
                return;
            }
            bool parry = c.JustGuardCount > _seen[index].JustGuards;
            bool hazard = c.HazardHitCount > _seen[index].Hazards;
            bool hit = hazard || (state.Action.Kind == ActionKind.Hitstun && c.LastDamagedTick != _seen[index].DamagedTick && c.GuardedCount == _seen[index].Guarded);
            if (!parry && !hit)
            {
                return;
            }
            var victim = new Vector3(state.Position.X, state.Position.Y, state.Position.Z);
            var velocity = new Vector2(state.Velocity.X, state.Velocity.Y);
            int attacker = !hazard && c.HasLastAttacker && c.LastAttacker < _feed.CharacterCount ? c.LastAttacker : -1;
            if (parry)
            {
                // ジャストガードの相手は LastAttacker に残らないので、いちばん近い人の側へ。
                attacker = Nearest(index, victim);
            }
            Vector2 toAttacker = Vector2.zero;
            if (attacker >= 0)
            {
                CharacterState other = _feed.GetState(attacker);
                toAttacker = new Vector2(other.Position.X - victim.x, other.Position.Y - victim.y);
            }
            Vector2 way = velocity.sqrMagnitude > 1f ? velocity.normalized : toAttacker.sqrMagnitude > 0.01f ? -toAttacker.normalized : Vector2.up;
            Vector2 contact = attacker >= 0 && toAttacker.magnitude < ContactRange
                ? new Vector2(Mathf.Clamp(toAttacker.x * 0.45f, -0.6f, 0.6f), Mathf.Clamp(toAttacker.y * 0.45f, -0.8f, 0.8f))
                : -way * 0.5f;
            if (_hits.Count >= MaxHits)
            {
                _hits.RemoveAt(0);
            }
            CharacterView view = parry ? _feed.ViewOf(index) : null;
            _hits.Add(new HitItem
            {
                World = victim + (Vector3)contact,
                Way = parry ? (toAttacker.x < 0f ? Vector2.left : Vector2.right) : way,
                Victim = index,
                DamagedTick = c.LastDamagedTick,
                Born = Time.unscaledTime,
                Stop = c.HitstopTicksLeft * SimTime.DeltaTime,
                ReleasedAt = parry || c.HitstopTicksLeft <= 0 ? Time.unscaledTime + HitAct.Strike : -1f,
                Power = c.FatalHitCount > _seen[index].Fatals ? 1f : Mathf.InverseLerp(WeakSpeed, StrongSpeed, velocity.magnitude),
                Seed = Hits * 11 + index,
                Color = parry ? (view != null && view.GuardEffect != null ? view.GuardEffect.Light : _feed.ColorOf(index)) : attacker >= 0 ? _feed.ColorOf(attacker) : HazardColor,
                Parry = parry,
            });
            if (parry)
            {
                Parries++;
            }
            else
            {
                Hits++;
            }
        }

        // ステージの危険（溶岩・つららなど）に当たったときの色。
        private static readonly Color HazardColor = new Color(1f, 0.55f, 0.18f);

        private int Nearest(int index, Vector3 from)
        {
            int nearest = -1;
            float best = ContactRange * ContactRange;
            for (int i = 0; i < _feed.CharacterCount; i++)
            {
                CharacterState other = _feed.GetState(i);
                if (i == index || other.Combat.IsWaitingToRespawn)
                {
                    continue;
                }
                float dx = other.Position.X - from.x;
                float dy = other.Position.Y - from.y;
                if (dx * dx + dy * dy < best)
                {
                    best = dx * dx + dy * dy;
                    nearest = i;
                }
            }
            return nearest;
        }

        // ヒットストップが終わった（または、別の攻撃を受けた・撃破された）命中を解放する。
        private void ReleaseHits()
        {
            for (int i = 0; i < _hits.Count; i++)
            {
                HitItem hit = _hits[i];
                if (hit.ReleasedAt >= 0f || hit.Victim >= _feed.CharacterCount)
                {
                    continue;
                }
                CombatState c = _feed.GetState(hit.Victim).Combat;
                if (c.HitstopTicksLeft <= 0 || c.LastDamagedTick != hit.DamagedTick || c.IsWaitingToRespawn)
                {
                    hit.ReleasedAt = Mathf.Max(Time.unscaledTime, hit.Born + HitAct.Strike);
                    _hits[i] = hit;
                    if (hit.Power >= LaunchPower && _audio != null)
                    {
                        // 強い命中は、吹き飛び始めにも風の音（溜めと解放を音でも分ける）。
                        _audio.Play(SoundId.Launch, Mathf.Lerp(0.6f, 1f, hit.Power), 0.05f);
                    }
                }
            }
        }

        // 所持コインが増えた人の近くで、フィールドから消えたコイン。
        private void WatchCoins(bool allowed)
        {
            CoinField field = _feed.Coins;
            if (field == null)
            {
                return;
            }
            _gainers.Clear();
            for (int i = 0; allowed && i < _seen.Length; i++)
            {
                if (_feed.GetState(i).Coins.Held > _seen[i].Held)
                {
                    _gainers.Add(i);
                }
            }
            if (_gainers.Count > 0)
            {
                foreach (KeyValuePair<int, FieldCoin> pair in _coins)
                {
                    if (field.IndexOf(pair.Key) < 0)
                    {
                        _goneCoins.Add(pair.Key);
                    }
                }
                foreach (int id in _goneCoins)
                {
                    PlayPick(id, _coins[id]);
                }
                _goneCoins.Clear();
            }
            RememberCoins();
        }

        private void PlayPick(int id, in FieldCoin coin)
        {
            var at = new Vector3(coin.Position.X, coin.Position.Y, 0f);
            bool near = false;
            foreach (int i in _gainers)
            {
                CharacterState state = _feed.GetState(i);
                near |= new Vector2(state.Position.X - at.x, state.Position.Y - at.y).sqrMagnitude < PickRange * PickRange;
            }
            foreach (PickItem item in _picks)
            {
                near &= item.Id != id;
            }
            if (!near)
            {
                return;
            }
            if (_picks.Count >= MaxPicks)
            {
                _picks.RemoveAt(0);
            }
            _picks.Add(new PickItem { World = at, Id = id, Value = coin.Value, Born = Time.unscaledTime });
            Picks++;
        }

        private void RememberCoins()
        {
            _coins.Clear();
            CoinField field = _feed.Coins;
            for (int i = 0; field != null && i < field.Coins.Count; i++)
            {
                FieldCoin coin = field.Coins[i];
                _coins[coin.Id] = coin;
            }
        }

        private void Play(Camera camera, int index)
        {
            Seen seen = _seen[index];
            _seen[index].ShownAt = Time.unscaledTime;
            bool full = Mine(index, seen.Attacker) && Time.unscaledTime - _lastFullAt > (_lastFullWasFatal ? AfterFatal : FullInterval);
            if (full)
            {
                _lastFullAt = Time.unscaledTime;
                _lastFullWasFatal = false;
                PlayedFull++;
            }
            Vector3 projected = camera.WorldToScreenPoint(seen.Position);
            var at = ActLayer.FromScreen(projected);
            if (projected.z <= 0f)
            {
                at = -at;
            }
            Vector2 edge = ToEdge(at, ActLayer.ScreenWidth);
            _items.Add(new Item
            {
                At = edge,
                Inward = Inward(edge, seen.Velocity),
                Born = Time.unscaledTime,
                Seed = Played * 7 + index,
                Color = _feed.ColorOf(index),
                Full = full,
            });
            Played++;
        }

        // この PC で操作している人が 1 人だけで、その人が victim か attacker か。
        private bool Mine(int victim, int attacker)
        {
            int locals = 0;
            bool mine = false;
            for (int i = 0; _local != null && i < _feed.CharacterCount; i++)
            {
                if (_local.TryPeekAim(i, out _))
                {
                    locals++;
                    mine |= i == victim || i == attacker;
                }
            }
            return mine && locals == 1;
        }

        private void PlayFatal(int index, in CharacterState state)
        {
            int attacker = state.Combat.HasLastAttacker ? state.Combat.LastAttacker : -1;
            if (!Mine(index, attacker) || Time.unscaledTime - _lastFullAt <= FullInterval)
            {
                return;
            }
            _lastFullAt = Time.unscaledTime;
            _lastFullWasFatal = true;
            FatalPictures++;
            ScreenShockwaves.Impact(new Vector3(state.Position.X, state.Position.Y, state.Position.Z), _feed.ColorOf(attacker >= 0 ? attacker : index));
        }

        private void PlayReturn(int index, in CharacterState state)
        {
            _returns.Add(new Item
            {
                World = new Vector3(state.Position.X, state.Position.Y, state.Position.Z),
                Born = Time.unscaledTime,
                Seed = Returns * 5 + index,
                Color = _feed.ColorOf(index),
            });
            Returns++;
            if (_audio != null)
            {
                // 操作している人（この PC）の復帰は普通の大きさ、ほかの人は小さく。
                bool local = _local != null && _local.TryPeekAim(index, out _);
                _audio.PlayIn(SoundId.Respawn, RespawnAct.Land, local ? 1f : 0.35f);
            }
        }

        /// <summary>画面（真ん中が原点、高さ 1080、幅 width）の外の点を、真ん中から見た方向の画面の端へ寄せる（中の点はそのまま）。</summary>
        public static Vector2 ToEdge(Vector2 at, float width)
        {
            float over = Mathf.Max(Mathf.Abs(at.x) / (width * 0.5f), Mathf.Abs(at.y) / (ShapeGraphic.Height * 0.5f));
            return over > 1f ? at / over : at;
        }

        /// <summary>演出の向き: 飛んでいった向きの逆に、画面の真ん中への向きを混ぜる（いつも画面の内側を向く）。</summary>
        public static Vector2 Inward(Vector2 at, Vector2 velocity)
        {
            Vector2 home = at.sqrMagnitude > 1f ? -at.normalized : Vector2.up;
            Vector2 back = velocity.sqrMagnitude > 1f ? -velocity.normalized : home;
            float along = Vector2.Dot(back, home);
            return (along > 0.2f ? back * 0.65f + home * 0.35f : home).normalized;
        }
    }
}
