using System.Collections.Generic;
using System.Numerics;

namespace Airerage.Core.Tutorial
{
    /// <summary>チュートリアルの手順の目標の種類（docs/23 T10-19。A-1）。</summary>
    public enum TutorialGoal : byte
    {
        /// <summary>輪（Target・Radius）に体の箱が触れる。RequireWire なら、ワイヤーでつながっている間だけ数える。</summary>
        ReachRing,

        /// <summary>ワイヤーをどこかへつなぐ（接続の段階になる）。</summary>
        AttachWire,

        /// <summary>ワイヤーを外してから SwingWindowTicks 以内に、空中で速さ Speed 以上になる（振り子の勢いで飛び出す）。</summary>
        Swing,

        /// <summary>的（ダミー）に攻撃を Count 回当てる。</summary>
        HitDummy,

        /// <summary>攻撃をガード（ジャストガードも）で Count 回受ける。</summary>
        Guard,

        /// <summary>特殊攻撃 1（Q）と特殊攻撃 2（E）の両方を出す。</summary>
        UseSkills,

        /// <summary>フィールドのコインを Count 個拾う。</summary>
        CollectCoins,

        /// <summary>所持コインを拠点で確定する（確定したコインが増える）。</summary>
        Bank,
    }

    /// <summary>チュートリアルの手順 1 つ（目標と、目標の場所・数）。文はここに持たず、表示の側が Id から引く。</summary>
    public sealed class TutorialStep
    {
        /// <summary>手順の名前（表示の文を引く鍵。"MOVE" など）。</summary>
        public readonly string Id;

        public readonly TutorialGoal Goal;

        /// <summary>輪の中心（ReachRing）。</summary>
        public readonly Vector2 Target;

        /// <summary>輪の半径（m。ReachRing）。</summary>
        public readonly float Radius;

        /// <summary>数（HitDummy・Guard・CollectCoins）。</summary>
        public readonly int Count;

        /// <summary>速さ（m/s。Swing）。</summary>
        public readonly float Speed;

        /// <summary>ワイヤーでつながっている間だけ輪を数える（ReachRing）。</summary>
        public readonly bool RequireWire;

        /// <summary>光らせるアンカーがあるか（AnchorPoint。WIRE・REEL で「ここにつなぐ」を見せる）。</summary>
        public readonly bool HasAnchor;

        /// <summary>光らせるアンカーの位置。</summary>
        public readonly Vector2 AnchorPoint;

        /// <summary>的が攻撃してくるか（Guard の手順の間だけ）。</summary>
        public bool DummyAttacks => Goal == TutorialGoal.Guard;

        public TutorialStep(string id, TutorialGoal goal, Vector2 target = default, float radius = 0f, int count = 1, float speed = 0f,
            bool requireWire = false, Vector2? anchor = null)
        {
            Id = id;
            Goal = goal;
            Target = target;
            Radius = radius;
            Count = count < 1 ? 1 : count;
            Speed = speed;
            RequireWire = requireWire;
            HasAnchor = anchor.HasValue;
            AnchorPoint = anchor ?? default;
        }
    }

    /// <summary>
    /// チュートリアルのコース（docs/23 T10-19。A-1）。ステージ ATHLETIC（中央の島の上が y 0、自分は (-5, 1)、的は (5, 1) に出る）の上で、
    /// 1 つの手順に 1 つのことだけを教える（スーパーマリオブラザーズの 1-1 と、Celeste の「安全な場所で試させる」考え方。ストリートファイター 6 と
    /// スカルガールズのチュートリアルのように、何のためにあるかも添えるのは表示の側）。輪の位置は SandboxOnlineSceneBuilder の地形と合わせる:
    /// - JUMP の輪は 1 回のジャンプ（頂点で体の上が y 約 4.2）では届かず、空中ジャンプ（約 6.6）で届く高さ。
    /// - WIRE・REEL は左の中段のアンカー (-9, 12) を光らせ、REEL の輪はその真下（巻き取らないと届かない高さ）。
    /// </summary>
    public static class TutorialCourse
    {
        /// <summary>ATHLETIC のアンカー（左の中段）。</summary>
        public static readonly Vector2 WireAnchor = new Vector2(-9f, 12f);

        /// <summary>SWING の速さ（m/s。走ってからのジャンプは約 15.3 なので、それより少し速い）。</summary>
        public const float SwingSpeed = 16f;

        /// <summary>ワイヤーを外してから、SWING の速さを数える長さ（ティック）。</summary>
        public const int SwingWindowTicks = 30;

        /// <summary>ATHLETIC のコース（10 の手順）。</summary>
        public static IReadOnlyList<TutorialStep> Athletic()
        {
            return new[]
            {
                new TutorialStep("MOVE", TutorialGoal.ReachRing, new Vector2(1.5f, 1f), 0.9f),
                new TutorialStep("JUMP", TutorialGoal.ReachRing, new Vector2(-3f, 6f), 0.9f),
                new TutorialStep("WIRE", TutorialGoal.AttachWire, anchor: WireAnchor),
                new TutorialStep("REEL", TutorialGoal.ReachRing, new Vector2(-9f, 8.5f), 1f, requireWire: true, anchor: WireAnchor),
                new TutorialStep("SWING", TutorialGoal.Swing, speed: SwingSpeed, anchor: WireAnchor),
                new TutorialStep("ATTACK", TutorialGoal.HitDummy, count: 3),
                new TutorialStep("GUARD", TutorialGoal.Guard, count: 2),
                new TutorialStep("SKILLS", TutorialGoal.UseSkills),
                new TutorialStep("COINS", TutorialGoal.CollectCoins, count: 3),
                new TutorialStep("BANK", TutorialGoal.Bank),
            };
        }
    }
}
