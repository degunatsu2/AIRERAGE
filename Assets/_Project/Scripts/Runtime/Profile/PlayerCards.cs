namespace Airerage.Runtime.Profile
{
    /// <summary>
    /// 試合に出ている人の、プレイヤーの札（称号と模様。L-2。docs/23 6.27）を教える相手（試合を進める部品）。見た目だけで、シミュレーションには
    /// 関わらない。ローカルの試合は 1P だけがプロフィールの札を持つ【仮】。ネットワーク対戦は開始のメッセージで全員の札を受け取る。
    /// </summary>
    public interface IPlayerCards
    {
        /// <summary>プレイヤー index の札（札がない人・範囲の外は PlayerCard.None）。</summary>
        PlayerCard CardOf(int index);
    }

    /// <summary>表示の部品が、試合を進める部品から札を読むための近道。</summary>
    public static class PlayerCards
    {
        /// <summary>source が札を教えるなら、プレイヤー index の札（教えなければ PlayerCard.None）。</summary>
        public static PlayerCard Of(object source, int index)
        {
            return source is IPlayerCards cards ? cards.CardOf(index) : PlayerCard.None;
        }

        /// <summary>プレイヤー index の札の模様（無地・札なしは null）。</summary>
        public static PatternDef PatternOf(object source, int index)
        {
            PlayerCard card = Of(source, index);
            return card.Pattern != 0 ? card.PatternDef : null;
        }

        /// <summary>プレイヤー index の札の称号（称号なしは null）。</summary>
        public static TitleDef TitleOf(object source, int index)
        {
            PlayerCard card = Of(source, index);
            return card.Title != 0 ? card.TitleDef : null;
        }
    }
}
