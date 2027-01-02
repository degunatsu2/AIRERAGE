using System;

namespace Airerage.Runtime.UI
{
    /// <summary>
    /// 公開の部屋の一覧と QUICK MATCH の画面（docs/23_quality_up_plan.md T10-24。NETWORK の下の QUICK MATCH・ROOM LIST。通信を使うので
    /// Net のアセンブリにある）。部屋に入れたら、この画面がネットワーク対戦のメニュー（待機所）へ引き継ぐ。
    /// </summary>
    public interface IRoomListMenu
    {
        bool IsShowing { get; }

        /// <summary>開く。quick なら QUICK MATCH（すぐ探し始める）、そうでなければ ROOM LIST（一覧を読み込む）。</summary>
        void Open(bool quick);

        /// <summary>隠す（探している途中なら、やめる）。</summary>
        void Close();

        /// <summary>戻る操作をした（メニューは NETWORK の下のページへ戻す。引数は戻る先の項目の鍵）。</summary>
        event Action<string> BackRequested;
    }
}
