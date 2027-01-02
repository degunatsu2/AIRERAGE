using System.Collections.Generic;
using Airerage.Core.Replay;

namespace Airerage.Runtime.Simulation
{
    /// <summary>
    /// リプレイの再生の様子（docs/23_quality_up_plan.md T10-10）。再生の操作の表示（ReplayHud）・カメラ（ReplayCamera）・結果と一時停止の
    /// 項目の名前が読む。位置はティックの数（記録の始めから）。
    /// </summary>
    public interface IReplayFeed
    {
        /// <summary>今の再生の位置（0〜Length）。</summary>
        int Position { get; }

        /// <summary>記録の長さ（ティック）。</summary>
        int Length { get; }

        /// <summary>見始める位置（切り抜いたリプレイの始め。切り抜いていなければ 0）。</summary>
        int ViewStart { get; }

        /// <summary>止めているか（再生の操作の一時停止。メニューの一時停止とは別）。</summary>
        bool Paused { get; }

        /// <summary>再生の速さの倍率（0.25〜4）。</summary>
        float Speed { get; }

        /// <summary>遠くへ飛んでいる途中か（少しずつ進めている）。</summary>
        bool Seeking { get; }

        /// <summary>切り抜きの始め（決めていなければ -1）。</summary>
        int ClipIn { get; }

        /// <summary>切り抜きの終わり（決めていなければ -1）。</summary>
        int ClipOut { get; }

        /// <summary>カメラが追う人（-1 はステージ全体）。</summary>
        int FollowTarget { get; }

        /// <summary>タイムラインの印（先読みで見つけた分）。</summary>
        IReadOnlyList<ReplayMark> Marks { get; }

        /// <summary>先読みの進み具合（0〜1）。</summary>
        float ScanProgress { get; }

        /// <summary>この版で結果がずれた位置（ずれていなければ -1。先読みか再生で見つけた早い方）。</summary>
        int DivergedAt { get; }

        /// <summary>記録したビルドがこのビルドと同じ版か。</summary>
        bool SameBuild { get; }

        /// <summary>操作の表示を隠しているか。</summary>
        bool HudHidden { get; }

        /// <summary>見出し（ステージ・モード・日時）。</summary>
        string Title { get; }

        /// <summary>最後に出した知らせ（保存した、など。なければ空）と、出した時刻（Time.unscaledTime）。</summary>
        string Message { get; }

        float MessageTime { get; }

        /// <summary>再生の操作を受け付けているか（結果や一時停止のメニューを出している間は受け付けない）。</summary>
        bool ControlsActive { get; }

        /// <summary>position（0〜Length）へ飛ぶ（タイムラインのクリック）。</summary>
        void SeekTo(int position);
    }
}
