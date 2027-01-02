using System;
using UnityEngine;

namespace Airerage.Runtime.UI
{
    /// <summary>
    /// メインメニューの項目の下のページ（docs/23 T10-2。D-107【仮】）: SINGLE の下に一人用のもの（VS CPU・タイムアタックなど）、NETWORK の下に
    /// ネットワークに関わるもの（ONLINE MATCH・ランキング・ショップなど）を、メインメニューと同じ見た目（白い背景・斜めの札・›››・右の見出しの札と
    /// 説明の札）で並べる。ギルティギア ストライヴのメインメニュー（大きな分類の下に Offline・Network のページ）を参考にした。
    /// - 項目は鍵（Key。"VS_CPU" など）で見分ける。決定で Chosen(鍵)、戻る操作で Cancelled。
    /// - まだ作っていない項目は作らない（ビルダーが作った項目だけ）。項目が 1 つしかなければ、メインメニューはこのページを飛ばしてその項目へ
    ///   進む（MenuScreens）。
    /// </summary>
    public sealed class SubMenuScreen : MonoBehaviour
    {
        /// <summary>SINGLE の下: CPU と対戦（今のシングルモード）。</summary>
        public const string VsCpu = "VS_CPU";

        /// <summary>SINGLE の下: チュートリアル（ATHLETIC で移動・ワイヤー・攻撃・ガード・技・コイン・拠点を 1 つずつ。docs/23 T10-19）。</summary>
        public const string Tutorial = "TUTORIAL";

        /// <summary>SINGLE の下: タイムアタック（1 人でステージのコインを全部集めるまでの時間。docs/23 T10-8）。</summary>
        public const string TimeAttack = "TIME_ATTACK";

        /// <summary>SINGLE の下: リプレイの一覧・再生・編集（docs/23 T10-10）。</summary>
        public const string Replays = "REPLAYS";

        /// <summary>NETWORK の下: 参加コード・LAN の接続の画面（今のネットワーク対戦のメニュー）。</summary>
        public const string OnlineMatch = "ONLINE_MATCH";

        /// <summary>NETWORK の下: 自動のマッチング（空いている公開の部屋に入り、なければ公開の部屋を立てる。docs/23 T10-24。O-2）。</summary>
        public const string QuickMatch = "QUICK_MATCH";

        /// <summary>NETWORK の下: 公開の部屋の一覧（選んで入る・公開の部屋を立てる。docs/23 T10-24。O-1）。</summary>
        public const string RoomList = "ROOM_LIST";

        /// <summary>NETWORK の下: リプレイの共有（共有コードで友だちと送り合う。docs/23 T10-12）。</summary>
        public const string ReplayShare = "REPLAY_SHARE";

        /// <summary>NETWORK の下: 自分の戦績（通算・試合の種類ごと・キャラクターごと・最近の試合。docs/23 T10-15。後で実績・称号・熟練度も）。</summary>
        public const string Profile = "PROFILE";

        /// <summary>NETWORK の下: 日替わりのミッションとショップ（ポイントで札の模様・称号・メニューの曲と交換する。docs/23 T10-28）。</summary>
        public const string Shop = "SHOP";

        /// <summary>NETWORK の下: ランキング（タイムアタックのステージごとの表と、ランク戦のシーズンの表。docs/23 T10-25）。</summary>
        public const string Ranking = "RANKING";

        [Tooltip("項目の鍵（_options と同じ順）")]
        [SerializeField] private string[] _keys = new string[0];
        [SerializeField] private MenuOption[] _options = new MenuOption[0];

        /// <summary>項目を決めた（鍵）。</summary>
        public event Action<string> Chosen;

        /// <summary>戻る操作をした。</summary>
        public event Action Cancelled;

        public bool IsShowing => gameObject.activeSelf;

        /// <summary>項目の数。</summary>
        public int Count => _options.Length;

        /// <summary>項目の鍵（並びの順）。</summary>
        public string KeyAt(int index) => _keys[index];

        /// <summary>鍵 key の項目（なければ null）。</summary>
        public MenuOption Option(string key)
        {
            int index = Array.IndexOf(_keys, key);
            return index >= 0 ? _options[index] : null;
        }

        /// <summary>鍵 key の項目があるか。</summary>
        public bool Has(string key) => Array.IndexOf(_keys, key) >= 0;

        /// <summary>設定する（シーンのビルダー用）。</summary>
        public void Configure(string[] keys, MenuOption[] options)
        {
            _keys = keys;
            _options = options;
        }

        private void Awake()
        {
            if (_keys.Length != _options.Length || _options.Length == 0)
            {
                Debug.LogError($"{name}: 項目の鍵（{_keys.Length}）と札（{_options.Length}）の数が合わないか、項目がありません", this);
                enabled = false;
                return;
            }
            for (int i = 0; i < _options.Length; i++)
            {
                string key = _keys[i];
                _options[i].Clicked.AddListener(() => Chosen?.Invoke(key));
                _options[i].Cancelled += () => Cancelled?.Invoke();
            }
        }

        /// <summary>出す（focus の鍵の項目を選んだ状態で。なければ最初の項目）。</summary>
        public void Show(string focus = null)
        {
            gameObject.SetActive(true);
            MenuOption option = focus != null ? Option(focus) : null;
            (option ?? _options[0]).SelectQuietly();
        }

        public void Hide()
        {
            gameObject.SetActive(false);
        }
    }
}
