using System.Collections;
using Airerage.Runtime.UI;

namespace Airerage.PlayMode.Tests
{
    /// <summary>メニューの画面を順にたどるテスト用の手順。</summary>
    internal static class MenuNavigation
    {
        /// <summary>
        /// メインメニューの NETWORK から、ネットワーク対戦の接続の画面を開く。NETWORK の下のページ（項目が 2 つ以上。docs/23 T10-2・T10-12 の
        /// REPLAY SHARE から）が出たら、その ONLINE MATCH を選ぶ。complete なら画面の切り替えの演出をそのたびに早送りする。
        /// </summary>
        public static IEnumerator OpenOnline(MenuScreens menu, bool complete = true)
        {
            menu.Network.Button.onClick.Invoke();
            if (complete && menu.Transition != null)
            {
                menu.Transition.Complete();
            }
            yield return null;
            if (menu.ShowingNetworkMenu)
            {
                menu.NetworkMenu.Option(SubMenuScreen.OnlineMatch).Button.onClick.Invoke();
                if (complete && menu.Transition != null)
                {
                    menu.Transition.Complete();
                }
                yield return null;
            }
        }
    }
}
