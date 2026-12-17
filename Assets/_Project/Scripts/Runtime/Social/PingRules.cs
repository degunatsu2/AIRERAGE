using System.Collections.Generic;
using UnityEngine;

namespace Airerage.Runtime.Social
{
    /// <summary>
    /// ピン（U-1。docs/23 T10-21）の決め方。Apex Legends のピンのように、指した所にある物で種類を決める（1 つのボタンで、言葉を使わずに
    /// 伝わる）: 敵 → コイン → 拠点 → それ以外は「ここ」。長押しは「助けて」（自分の場所）。どれも表示だけのもので、試合には入らない。
    /// </summary>
    public static class PingRules
    {
        /// <summary>敵・コインを指したとみなす距離（m）【仮】。</summary>
        public const float PickRadius = 2.5f;

        /// <summary>拠点を指したとみなす、拠点の輪の外の余り（m）【仮】。</summary>
        public const float BankMargin = 1.5f;

        /// <summary>長押しで「助けて」にするまでの秒数【仮】。</summary>
        public const float HoldSeconds = 0.35f;

        /// <summary>ゲームパッドで、右スティックの向きに指す距離（m。倒していなければ自分の場所）【仮】。</summary>
        public const float GamepadReach = 10f;

        /// <summary>ピンを画面に出しておく秒数。</summary>
        public const float Lifetime = 5f;

        /// <summary>
        /// point を指したピンの種類と、印を置く場所（指した物の場所）。enemies は見えている敵だけ（煙の中・透明の敵は入れない。隠れている
        /// 物は明かさない）。bank は今の拠点（なければ null）。
        /// </summary>
        public static PingKind Resolve(Vector2 point, IReadOnlyList<Vector2> enemies, IReadOnlyList<Vector2> coins, Vector2? bank,
            float bankRadius, out Vector2 at)
        {
            if (TryNearest(point, enemies, PickRadius, out at))
            {
                return PingKind.Enemy;
            }
            if (TryNearest(point, coins, PickRadius, out at))
            {
                return PingKind.Coin;
            }
            if (bank.HasValue && (point - bank.Value).magnitude <= bankRadius + BankMargin)
            {
                at = bank.Value;
                return PingKind.Bank;
            }
            at = point;
            return PingKind.Here;
        }

        private static bool TryNearest(Vector2 point, IReadOnlyList<Vector2> candidates, float radius, out Vector2 nearest)
        {
            nearest = point;
            if (candidates == null)
            {
                return false;
            }
            float best = radius * radius;
            bool found = false;
            for (int i = 0; i < candidates.Count; i++)
            {
                float distance = (candidates[i] - point).sqrMagnitude;
                if (distance <= best)
                {
                    best = distance;
                    nearest = candidates[i];
                    found = true;
                }
            }
            return found;
        }
    }

    /// <summary>ピンのボタンの押し方（短く押して離した・長押しになった）。</summary>
    public enum PingGesture
    {
        None,

        /// <summary>短く押して離した（指した所のピン）。</summary>
        Tap,

        /// <summary>押し続けて HoldSeconds になった（「助けて」）。離すまで次は出さない。</summary>
        Hold,
    }

    /// <summary>ピンのボタンの押し方を見分ける（毎フレーム Update を呼ぶ）。</summary>
    public sealed class PingButton
    {
        private bool _held;
        private bool _holdFired;
        private float _heldFor;

        /// <summary>今のフレームのボタンの状態から、ピンを出すか。</summary>
        public PingGesture Update(bool held, float deltaTime)
        {
            if (held)
            {
                if (!_held)
                {
                    _held = true;
                    _holdFired = false;
                    _heldFor = 0f;
                    return PingGesture.None;
                }
                _heldFor += Mathf.Max(0f, deltaTime);
                if (!_holdFired && _heldFor >= PingRules.HoldSeconds)
                {
                    _holdFired = true;
                    return PingGesture.Hold;
                }
                return PingGesture.None;
            }
            if (!_held)
            {
                return PingGesture.None;
            }
            _held = false;
            return _holdFired ? PingGesture.None : PingGesture.Tap;
        }

        /// <summary>押していないことにする（試合が変わったときなど）。</summary>
        public void Reset()
        {
            _held = false;
            _holdFired = false;
            _heldFor = 0f;
        }
    }
}
