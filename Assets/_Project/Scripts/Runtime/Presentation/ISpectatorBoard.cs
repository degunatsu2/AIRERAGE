namespace Airerage.Runtime.Presentation
{
    /// <summary>
    /// 観戦の人の、全員の札の帯（SpectatorBoardHud。docs/23 T10-22。O-5）を出す相手（今はネットワーク対戦の OnlineRunner）。
    /// 帯を出している間は、ほかの表示（右上の札・下の技の札・観戦の案内）は帯に任せて描かない。
    /// </summary>
    public interface ISpectatorBoard
    {
        /// <summary>帯を出しているか（試合中に観戦していて、帯を隠していない。試合の後のリプレイを見せている間は出さない）。</summary>
        bool SpectatorBoardShown { get; }

        /// <summary>カメラが追っている人の番号。</summary>
        int ViewedPlayer { get; }

        /// <summary>カメラで追う人を index にする（抜けた人・範囲の外は何もしない）。帯の札をクリックしたとき。</summary>
        void ViewPlayer(int index);
    }
}
