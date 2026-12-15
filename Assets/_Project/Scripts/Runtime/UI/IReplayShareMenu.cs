using System;

namespace Airerage.Runtime.UI
{
    /// <summary>
    /// リプレイの共有の画面（docs/23_quality_up_plan.md T10-12。NETWORK の下の REPLAY SHARE。Net のアセンブリにある）。メニュー（MenuScreens）は
    /// この面だけを知り、送るリプレイを選ぶ一覧（ReplayListScreen の ShowPicker）と、受け取ったリプレイを見る一覧へのつなぎを受け持つ。
    /// </summary>
    public interface IReplayShareMenu
    {
        bool IsShowing { get; }

        /// <summary>開く（送っている途中なら、そのまま続きを見せる）。</summary>
        void Open();

        /// <summary>path のリプレイを送り始めて、画面を出す（送るリプレイを選ぶ一覧で選んだとき）。</summary>
        void Send(string path);

        /// <summary>隠す（送っている途中なら、やめる）。</summary>
        void Close();

        /// <summary>戻る操作をした（メニューは NETWORK の下のページへ戻す）。</summary>
        event Action BackRequested;

        /// <summary>SEND を選んだ（メニューは送るリプレイを選ぶ一覧を出す）。</summary>
        event Action PickRequested;

        /// <summary>受け取ったリプレイを見る（メニューは、そのファイルを選んだリプレイの一覧を出す）。</summary>
        event Action<string> WatchRequested;
    }
}
