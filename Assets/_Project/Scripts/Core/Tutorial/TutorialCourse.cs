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

    /// <summary>
    /// チュートリアルのステージに、手順に合わせて初めて出す物（2026-12-22 のユーザーの要望: 最初は足場だけを出し、必要な段階になって初めて
    /// ほかの物を出す）。
    /// </summary>
    [System.Flags]
    public enum TutorialProps : byte
    {
        None = 0,

        /// <summary>ワイヤーがつながる物（アンカーと、オレンジに光る足場）と、ワイヤーの照準。</summary>
        Anchors = 1,

        /// <summary>的（ダミー）。</summary>
        Dummy = 2,

        /// <summary>画面の下の技の札。</summary>
        SkillPlates = 4,

        /// <summary>コインと、コインの枚数の表示。</summary>
        Coins = 8,

        /// <summary>拠点とミニマップ。</summary>
        Bank = 16,

        All = Anchors | Dummy | SkillPlates | Coins | Bank,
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

        /// <summary>この手順で初めて出す物（この手順から後はずっと出しておく）。</summary>
        public readonly TutorialProps Reveals;

        /// <summary>的が攻撃してくるか（Guard の手順の間だけ）。</summary>
        public bool DummyAttacks => Goal == TutorialGoal.Guard;

        public TutorialStep(string id, TutorialGoal goal, Vector2 target = default, float radius = 0f, int count = 1, float speed = 0f,
            bool requireWire = false, Vector2? anchor = null, TutorialProps reveals = TutorialProps.None)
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
            Reveals = reveals;
        }
    }

    /// <summary>
    /// チュートリアルのコース（docs/23 T10-19・6.30。A-1）。チュートリアル専用の簡易なステージ（Stage_Tutorial。エディタの TutorialStage が
    /// この場所の値で作る。2026-12-22 のユーザーの要望）の上で、1 つの手順に 1 つのことだけを教える（スーパーマリオブラザーズの 1-1 と、
    /// Celeste の「安全な場所で試させる」考え方。ストリートファイター 6 とスカルガールズのチュートリアルのように、何のためにあるかも添えるのは
    /// 表示の側）。初めは足場だけで、手順の Reveals の物をその手順で初めて出す（目に入る物は触れてよい物と思われるので、
    /// まだ教えていない物は置かない）。
    /// - 床は 2 つ（右の広い床 x -8〜22 と、左の床 x -26〜-14。間の 6m の谷をワイヤーか走ってからのジャンプで渡る）。上の面はどちらも y 0。
    /// - JUMP の輪は 1 回のジャンプ（頂点で体の上が y 約 4.2）では届かず、空中ジャンプ（約 6.6）で届く高さ。
    /// - WIRE・REEL は谷の上のアンカーを光らせ、REEL の輪はそのすぐ下（巻き取り切った所）。説明の札に隠れない高さにする。振り子で左の床へ渡れる。
    /// - コインは右の床の上を右上へ並べ、オレンジの足場の上まで続く。拠点は左の床の上（コインと反対の側なので、谷を渡って届けに行く）。
    /// </summary>
    public static class TutorialCourse
    {
        /// <summary>自分の出現位置。</summary>
        public static readonly Vector2 PlayerSpawn = new Vector2(-5f, 1f);

        /// <summary>的の出現位置。</summary>
        public static readonly Vector2 DummySpawn = new Vector2(5f, 1f);

        /// <summary>谷の上のアンカー。</summary>
        public static readonly Vector2 WireAnchor = new Vector2(-10f, 8.4f);

        /// <summary>拠点（左の床の上。1 か所だけなので移らない）。</summary>
        public static readonly Vector2 BankSpot = new Vector2(-19f, 4.6f);

        /// <summary>コイン（どれも 1 枚。右の床の上からオレンジの足場の上へ）。</summary>
        public static readonly IReadOnlyList<Vector2> CoinSpots = new[]
        {
            new Vector2(2.5f, 2.6f), new Vector2(4f, 3.6f), new Vector2(5.5f, 4.4f), new Vector2(7f, 5.1f), new Vector2(8.6f, 5.8f),
            new Vector2(11.5f, 7.2f), new Vector2(13f, 7.4f), new Vector2(14.5f, 7.2f),
        };

        /// <summary>SWING の速さ（m/s。走ってからのジャンプは約 15.3 なので、それより少し速い）。</summary>
        public const float SwingSpeed = 16f;

        /// <summary>ワイヤーを外してから、SWING の速さを数える長さ（ティック）。</summary>
        public const int SwingWindowTicks = 30;

        /// <summary>コース（10 の手順）。</summary>
        public static IReadOnlyList<TutorialStep> Create()
        {
            return new[]
            {
                new TutorialStep("MOVE", TutorialGoal.ReachRing, new Vector2(1.5f, 1f), 0.9f),
                new TutorialStep("JUMP", TutorialGoal.ReachRing, new Vector2(-3f, 6f), 0.9f),
                new TutorialStep("WIRE", TutorialGoal.AttachWire, anchor: WireAnchor, reveals: TutorialProps.Anchors),
                new TutorialStep("REEL", TutorialGoal.ReachRing, new Vector2(-10f, 6.8f), 1f, requireWire: true, anchor: WireAnchor),
                new TutorialStep("SWING", TutorialGoal.Swing, speed: SwingSpeed, anchor: WireAnchor),
                new TutorialStep("ATTACK", TutorialGoal.HitDummy, count: 3, reveals: TutorialProps.Dummy),
                new TutorialStep("GUARD", TutorialGoal.Guard, count: 2),
                new TutorialStep("SKILLS", TutorialGoal.UseSkills, reveals: TutorialProps.SkillPlates),
                new TutorialStep("COINS", TutorialGoal.CollectCoins, count: 3, reveals: TutorialProps.Coins),
                new TutorialStep("BANK", TutorialGoal.Bank, reveals: TutorialProps.Bank),
            };
        }
    }
}
