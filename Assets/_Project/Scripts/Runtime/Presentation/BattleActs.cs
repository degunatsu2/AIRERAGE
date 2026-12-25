using System;
using System.Collections.Generic;
using Airerage.Core.Combat;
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

        private readonly ISimulationFeed _feed;
        private readonly ILocalAimSource _local;
        private readonly ActLayer _layer;
        private readonly Action<ShapeBrush, float> _paint;
        private readonly KnockoutAct _act = new KnockoutAct();
        private readonly RespawnAct _respawn = new RespawnAct();
        private readonly List<Item> _items = new List<Item>();
        private readonly List<Item> _returns = new List<Item>();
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

        private struct Seen
        {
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
            _layer = ActLayer.Create(owner, "BattleActs", -1);
            _paint = Paint;
        }

        /// <summary>これまでに出した撃破の数と、そのうち画面全体の絵を出した数（テスト用）。</summary>
        public int Played { get; private set; }
        public int PlayedFull { get; private set; }

        /// <summary>これまでに出した FATAL の画面全体の絵の数と、復帰の数（テスト用）。</summary>
        public int FatalPictures { get; private set; }
        public int Returns { get; private set; }

        /// <summary>今出している数（テスト用）。</summary>
        public int Active => _items.Count + _returns.Count;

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
            if (Active > 0)
            {
                _camera = camera;
                _act.Flash = AccessibilitySettings.Current.Flash01;
                _layer.Draw(_paint);
            }
        }

        private Camera _camera;

        private void Paint(ShapeBrush b, float width)
        {
            float now = Time.unscaledTime;
            foreach (Item item in _returns)
            {
                Vector3 foot = _camera != null ? _camera.WorldToScreenPoint(item.World) : Vector3.zero;
                if (foot.z <= 0f)
                {
                    continue;
                }
                // 大きさは、画面の中のキャラクターの大きさに合わせる（ステージ全体を映すカメラでは小さい）。
                Vector2 at = ActLayer.FromScreen(foot);
                float metre = Mathf.Abs(ActLayer.FromScreen(_camera.WorldToScreenPoint(item.World + _camera.transform.up)).y - at.y);
                _respawn.Paint(b, at, metre, now - item.Born, item.Seed, item.Color);
            }
            foreach (Item item in _items)
            {
                _act.Paint(b, width, item.At, item.Inward, now - item.Born, item.Seed, item.Color, item.Full);
            }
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
                _seen = new Seen[count];
                for (int i = 0; i < count; i++)
                {
                    _seen[i].ShownAt = float.NegativeInfinity;
                    Remember(i, _feed.GetState(i));
                }
                return;
            }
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
            if (state.Combat.IsWaitingToRespawn)
            {
                return;
            }
            _seen[index].Attacker = state.Combat.HasLastAttacker ? state.Combat.LastAttacker : -1;
            _seen[index].Position = new Vector3(state.Position.X, state.Position.Y, state.Position.Z);
            _seen[index].Velocity = new Vector2(state.Velocity.X, state.Velocity.Y);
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
