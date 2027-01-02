using Airerage.Runtime.Data;
using Airerage.Runtime.Presentation;
using Airerage.Runtime.Profile;
using UnityEngine;

namespace Airerage.Runtime.UI
{
    /// <summary>
    /// メインメニューの主役（docs/15 6.84）: 右いっぱいの大きな名前（MenuHeroWord）の前に、最後に選んだキャラクターの 3D モデルが立ち、選んでいる項目ごとに姿を変える
    /// （SelectModelStage の Pose）。人型の 3D モデルがまだないキャラクターなら、代わりのキャラクター（STORM RUNNER）。
    /// どのページの物でもなく、メニューのいちばん奥に置く。SINGLE・NETWORK の下のページへ移っても、そのまま立っていて、名前と姿だけが変わる。
    /// 舞台（_stage）がなければ、名前だけを出す。2026-12-31 からはこの形（1 人のキャラクターが目立ちすぎるため。ユーザーの指示。戻すときは FlowSceneBuilder.ShowsHeroModel）。
    /// 出すのは MainMenuBackdrop（項目を選んだとき）、しまうのは MenuScreens（この主役を使わない画面へ移ったとき）。
    /// </summary>
    public sealed class MenuHero : MonoBehaviour
    {
        [SerializeField] private MenuHeroWord _word;
        [Tooltip("キャラクターの 3D モデルの舞台（なければ、名前だけを出す）")]
        [SerializeField] private SelectModelStage _stage;
        [SerializeField] private CharacterRoster _roster;
        [Tooltip("人型の 3D モデルがないキャラクターの代わりに出すキャラクター")]
        [SerializeField] private CharacterConfigAsset _standIn;

        private CharacterConfigAsset _character;
        private int _palette;
        private CanvasGroup _group;
        private bool _veiled;

        /// <summary>出しているか。</summary>
        public bool Showing { get; private set; }

        /// <summary>今の名前（テスト用）。</summary>
        public string Word => _word != null ? _word.Word : string.Empty;

        /// <summary>モデルの舞台（なければ null。テストと撮影用）。</summary>
        public SelectModelStage Stage => _stage;

        /// <summary>今立っているキャラクター（舞台がなければ null。テスト用）。</summary>
        public CharacterConfigAsset Character => _character;

        /// <summary>設定する（シーンのビルダー用）。</summary>
        public void Configure(MenuHeroWord word, SelectModelStage stage, CharacterRoster roster, CharacterConfigAsset standIn)
        {
            _word = word;
            _stage = stage;
            _roster = roster;
            _standIn = standIn;
        }

        /// <summary>項目の名前 word と姿 pose を出す。accent は項目の色、panel は左の面の右の端（画面の幅に対する割合）。</summary>
        public void Show(string word, Color accent, in MenuPose pose, float panel)
        {
            if (!Showing)
            {
                Choose();
                Showing = true;
            }
            _word.Panel = panel;
            _word.Show(word, accent);
            if (_stage != null)
            {
                _stage.Pose(_character, _palette, pose);
            }
        }

        /// <summary>
        /// 見せない間（前の画面がまだ見えている間。ScreenTransition.Covering）。姿は用意しておき、false に戻ったときに登場の動きをはじめから見せる。
        /// </summary>
        public bool Veiled
        {
            get => _veiled;
            set
            {
                if (_veiled == value)
                {
                    return;
                }
                _veiled = value;
                if (_group == null && !TryGetComponent(out _group))
                {
                    _group = gameObject.AddComponent<CanvasGroup>();
                    _group.interactable = false;
                    _group.blocksRaycasts = false;
                }
                _group.alpha = value ? 0f : 1f;
                if (!value && Showing)
                {
                    _word.Replay();
                    if (_stage != null)
                    {
                        _stage.Enter();
                    }
                }
            }
        }

        /// <summary>しまう（名前は板が消し、モデルは右へ滑り出る）。</summary>
        public void Hide()
        {
            if (!Showing)
            {
                return;
            }
            Showing = false;
            if (Application.isPlaying)
            {
                _word.Show(string.Empty, Color.clear);
            }
            else
            {
                _word.Clear();
            }
            if (_stage == null)
            {
                return;
            }
            if (Application.isPlaying)
            {
                _stage.Dismiss();
            }
            else
            {
                _stage.Hide();
            }
        }

        // 最後に選んだキャラクターと、その色違い。
        private void Choose()
        {
            if (_stage == null)
            {
                return;
            }
            CharacterConfigAsset last = _roster != null ? _roster.Get(PlayerPrefs.GetInt(CharacterRoster.SelectedPreferenceKey, 0)) : null;
            _character = _stage.HasPoses(last) ? last : _standIn;
            _palette = CharacterPalettes.HasColors(_character) ? ProfileStore.Default.Load().ColorOf(_character.name) : 0;
        }
    }
}
