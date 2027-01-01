using Airerage.Core.Simulation;
using UnityEngine;

namespace Airerage.Runtime.Presentation
{
    /// <summary>
    /// 鳥（秋の森。StageTrapKind.Bird。2026-12-02 の要望。表示だけ。川辺に多いアオサギ）。位置は Core（StageTrap.TryGetBird）、足から下げた
    /// アクセサリ（菱形のアンカー）は体の中心 + StageTrap.BirdAnchorOffset（ワイヤーがつながる所。Core の AddAnchors と同じ）。
    /// 動きは実際のアオサギを手本にした（docs/16 6.15 の出典）: 首を S 字に縮めて頭を肩に引き寄せ、足は尾の後ろへまっすぐ伸ばし、
    /// 弓なりの大きな翼でゆっくり重く羽ばたく（毎秒 2 回ほど）。ときどき翼を広げたまま短く滑空する。打ち下ろしで体がわずかに浮く。
    /// 見た目は、羽を 1 枚ずつ並べた 3D モデル（docs/16 6.33）。
    /// </summary>
    public sealed class HeronView : AnimalViewBase
    {
        [SerializeField] private Transform _root;
        [Tooltip("体の向き（頭は +X）")]
        [SerializeField] private Transform _pose;
        [Tooltip("3D モデルの骨（docs/16 6.33）")]
        [SerializeField] private AnimalRig _rig;
        [Tooltip("足から下げた菱形のアクセサリ（アンカー）")]
        [SerializeField] private Transform _charm;
        [Tooltip("足首からアクセサリへ垂れるひも（長さ 1 の、上が +Y の棒）")]
        [SerializeField] private Transform _cord;

        /// <summary>モデルの大きさ（実物の何倍か。翼を広げて約 4.2m）。</summary>
        public const float Scale = 2.25f;

        // 両足のかかとの下（ひもを結ぶ所。モデルの中の位置）。
        private static readonly Vector3 LeftAnkle = new Vector3(-0.42f, -0.038f, 0.021f);
        private static readonly Vector3 RightAnkle = new Vector3(-0.42f, -0.038f, -0.021f);
        private static readonly string[] Arm = { "Arm.L", "Arm.R" };
        private static readonly string[] Forearm = { "Forearm.L", "Forearm.R" };
        private static readonly string[] Hand = { "Hand.L", "Hand.R" };
        private static readonly string[] Tip = { "Tip.L", "Tip.R" };

        /// <summary>羽ばたきの回数（毎秒）と、滑空の間隔・長さ（秒）。</summary>
        public const float WingbeatHz = 2f;
        public const float GlideEvery = 7f;
        public const float GlideSeconds = 1.3f;

        /// <summary>今見えているか（テスト用）。</summary>
        public bool Shown { get; private set; }

        /// <summary>アクセサリの位置（テスト用）。</summary>
        public Vector3 CharmPosition => _charm != null ? _charm.position : Vector3.zero;

        /// <summary>設定する（シーンのビルダー用）。</summary>
        public void Configure(Transform root, Transform pose, AnimalRig rig, Transform charm, Transform cord)
        {
            _root = root;
            _pose = pose;
            _rig = rig;
            _charm = charm;
            _cord = cord;
        }

        public override Transform Body => _root;

        protected override int PreviewAge(StageTrap trap)
        {
            return (int)(trap.EventTicks * 0.42f);
        }

        protected override void Render()
        {
            if (_root == null || _rig == null || !Clock(out StageTrap trap, out int tick, out int seed, out float between))
            {
                return;
            }
            Shown = trap.TryGetBird(tick, seed, out int age, out System.Numerics.Vector2 body, out _, out int direction);
            if (_root.gameObject.activeSelf != Shown)
            {
                _root.gameObject.SetActive(Shown);
            }
            if (!Shown)
            {
                return;
            }
            Vector3 position = ToVector3(body);
            if (trap.TryGetBird(tick + 1, seed, out int nextAge, out System.Numerics.Vector2 next, out _, out _) && nextAge == age + 1)
            {
                position = Vector3.Lerp(position, ToVector3(next), between);
            }
            float time = (age + between) / 60f;
            // 羽ばたき（滑空の間は翼を弓なりに広げたまま止める。入りと出は 0.3 秒ほどかけて移る）。
            float into = Mathf.Repeat(time, GlideEvery) - (GlideEvery - GlideSeconds);
            float glide = Smooth(into / 0.3f) * Smooth((GlideSeconds - into) / 0.3f);
            float phase = time * WingbeatHz * Mathf.PI * 2f;
            float beat = Mathf.Cos(phase) * (1f - glide);
            float lift = -0.07f * beat;
            _root.position = position + new Vector3(0f, lift, 0f);
            if (_pose != null)
            {
                // 進む向きへ。体はわずかに頭を上げる。
                _pose.localRotation = Quaternion.Euler(0f, direction > 0 ? 0f : 180f, 0f) * Quaternion.Euler(0f, 0f, 4f + 2f * beat);
            }
            Wings(phase, glide);
            // 首と頭は羽ばたきに逆らってほとんど動かない（頭を安定させる）。足は体の揺れに少し遅れて上下する。
            _rig.Turn("NeckBase", -1.5f * beat);
            _rig.Turn("NeckTop", 1f * beat);
            _rig.Turn("Head", -3.5f - 1.5f * beat);
            _rig.Turn("Tail", Mathf.Lerp(5f * Mathf.Cos(phase - 1.1f), -3f, glide));
            float trail = 2.5f * Mathf.Cos(phase - 1.4f) * (1f - glide);
            _rig.Turn("Leg.L", trail);
            _rig.Turn("Leg.R", trail * 0.8f);
            _rig.Turn("Foot.L", -4f + trail);
            _rig.Turn("Foot.R", -4f + trail);
            if (_charm != null)
            {
                // アクセサリはアンカーの位置そのもの（体の揺れでずらさない）。くるくると少し回る。
                _charm.position = position + ToVector3(StageTrap.BirdAnchorOffset);
                _charm.rotation = Quaternion.Euler(0f, 25f * Mathf.Sin(time * 1.3f), 45f);
            }
            if (_cord != null && _charm != null)
            {
                Vector3 tie = (_rig.Point("Leg.L", LeftAnkle) + _rig.Point("Leg.R", RightAnkle)) * 0.5f;
                Vector3 hang = _charm.position + Vector3.up * 0.4f - tie;
                _cord.position = tie;
                _cord.rotation = Quaternion.FromToRotation(Vector3.down, hang);
                _cord.localScale = new Vector3(1f, hang.magnitude, 1f);
            }
        }

        // 羽ばたき: 付け根 → ひじ → 手首 → 指の順に少しずつ遅れて動く。打ち下ろしは翼を伸ばし、打ち上げは手首をたたんで空気を逃がす。
        // 指の先の長い羽は、打ち下ろしで空気に押されて上へしなる。
        private void Wings(float phase, float glide)
        {
            float up = Mathf.Max(0f, -Mathf.Sin(phase)) * (1f - glide);
            // 滑空の形: 腕をわずかに上げ、手首から先を下げる（弓なり）。
            float arm = Mathf.Lerp(27f * Mathf.Cos(phase) + 7f, 7f, glide);
            float fore = Mathf.Lerp(15f * Mathf.Cos(phase - 0.55f) - 5f, -9f, glide);
            float hand = Mathf.Lerp(17f * Mathf.Cos(phase - 1.05f) - 3f, -7f, glide);
            float tip = Mathf.Lerp(16f * Mathf.Cos(phase - 1.75f) + 5f, 5f, glide);
            for (int i = 0; i < 2; i++)
            {
                // 左の翼（+Z）を上げるのは X 軸の負の向き。後ろへたたむのは、左は Y 軸の負の向き。右はどちらも逆。
                float side = i == 0 ? 1f : -1f;
                _rig.Turn(Arm[i], 4f * Mathf.Sin(phase) * (1f - glide), -side * 11f * up, -side * arm);
                _rig.Turn(Forearm[i], 0f, side * 22f * up, -side * fore);
                _rig.Turn(Hand[i], 0f, -side * 38f * up, -side * hand);
                _rig.Turn(Tip[i], 0f, -side * 6f * up, -side * tip);
            }
        }
    }
}
