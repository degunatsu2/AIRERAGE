namespace Airerage.Runtime.UI
{
    /// <summary>
    /// ネットワーク対戦のメニュー（docs/15 T6-7）。中身は通信を使うので Net のアセンブリにあり（OnlineMenu）、メインメニュー（MenuScreens）は
    /// この形でだけ呼ぶ（Runtime は Net を参照しない）。
    /// </summary>
    public interface IOnlineMenu
    {
        /// <summary>つながっているか（試合から戻ったときに、ネットワーク対戦のメニューを開き直すのに使う）。</summary>
        bool IsConnected { get; }

        /// <summary>開く（つながっていなければホスト・参加の画面、つながっていれば今の段階の画面）。</summary>
        void Open();

        /// <summary>
        /// 抜けたときに戻る NETWORK の下のページの項目（SubMenuScreen の鍵。ONLINE MATCH・QUICK MATCH・ROOM LIST のどれから入ったか。
        /// docs/23 T10-24）。
        /// </summary>
        string ReturnKey { get; set; }

        /// <summary>つなぐ前の画面（ホスト・参加）を出しているか（この間は、メニューの主役を立たせておく。docs/15 6.84）。</summary>
        bool ShowingConnect { get; }
    }
}
