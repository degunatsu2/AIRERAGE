using Airerage.Runtime.Audio;
using Airerage.Runtime.Presentation;
using Airerage.Runtime.Simulation;
using Airerage.Runtime.UI.Shapes;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using Airerage.Runtime.Settings;
using Airerage.Runtime.Social;

namespace Airerage.Runtime.UI
{
    /// <summary>
    /// 結果の画面の項目（docs/15 T6-8）: REMATCH（同じ人・同じキャラクター・同じステージで再戦）、CHARACTER SELECT（同じ人のまま
    /// キャラクター選択へ）、MAIN MENU（メニューへ）。結果（MatchHud の順位の表）が出たら、画面の下に横に並べて出す。キーボード（矢印・
    /// Enter）、ゲームパッド（十字キー・スティック・A）、マウスで選べる。ネットワーク対戦では、REMATCH と CHARACTER SELECT はホストだけが
    /// 押せる（ほかの人は「ホストを待つ」）。ネットワーク対戦の 3 つ目の項目は MAIN MENU ではなく BACK ROOM（ホストが全員を待機所へ戻す。
    /// 途中から部屋に入った人がいる間は、REMATCH と CHARACTER SELECT を押せない。2026-11-03 のユーザーの要望）。
    /// ネットワーク対戦では、画面の右上に EXIT（左向きに開いたドアと右向きの矢印の印）も出し、押すと自分だけ部屋を出てメニューへ戻る
    /// （2026-11-03 のユーザーの要望。ホストが押すと部屋がなくなり、ほかの人は「ホストとの接続が切れました」になる）。
    /// 結果の表（2 ページ。ResultsView）のページは、Tab・Q・E ／ LB・RB で切り替える（docs/23 6.30）。
    /// 出している間は、カメラの操作（十字キーのズーム）を止める（一時停止と同じ。項目を選ぶとカメラが寄り引きしないように）。
    /// 一時停止のメニューを開いている間は、選んでいる項目を奪わない。
    /// 結果を出している間は、試合中の表示（技の札、右上の表、お知らせ、コンボ、画面の端の札、頭上の数など）を止めて消す
    /// （_hideDuringResults。結果に重なって見えなかった。ユーザーの指摘、2026-10-19）。閉じたら（再戦）戻す。
    /// 背景を暗くする面は、この画面のいちばん後ろに敷く（_shade。結果の札と同じく、項目は暗くしない。2026-12-22 のユーザーの指摘）。
    /// 選んでいない項目を半分の濃さに下げる動き（MenuOption の Recede）も、暗い背景では押せないように見えるので、ここでは使わない。
    /// タイムアタックの結果は背景を暗くしないので、面も出さない。
    /// </summary>
    public sealed class ResultsMenu : MonoBehaviour
    {
        [Tooltip("試合を進める側（LocalMatchRunner か OnlineRunner。IMatchControls）")]
        [SerializeField] private MonoBehaviour _controls;
        [Tooltip("結果を出しているかを知る（MatchHud.ShowingResults）")]
        [SerializeField] private MatchHud _hud;
        [Tooltip("止めるカメラの操作（入力のアセットの Camera。なくてもよい）")]
        [SerializeField] private InputActionAsset _inputActions;
        [SerializeField] private GameObject _panel;
        [SerializeField] private MenuOption _rematch;
        [SerializeField] private MenuOption _characterSelect;
        [SerializeField] private MenuOption _menu;
        [Tooltip("右上の EXIT（ネットワーク対戦だけ出す。自分だけ部屋を出る）")]
        [SerializeField] private MenuOption _exit;
        [Tooltip("EXIT の印（ドアと矢印。絵は起動時にコードで描く）")]
        [SerializeField] private RawImage _exitIcon;
        [SerializeField] private Text _note;
        [Tooltip("結果を出している間は止める、試合中の表示")]
        [SerializeField] private Behaviour[] _hideDuringResults = new Behaviour[0];

        private IMatchControls _target;
        // ネットワーク対戦の再戦の投票（A-11）とエモート（U-2）。docs/23 T10-21。ほかのモードでは null。
        private IRematchVote _vote;
        private ISocialFeed _social;
        private Text _emoteHint;
        private bool _emoteLayer;
        private string _voteState = string.Empty;
        private bool _voted;
        private bool _votable;
        private PauseMenu _pause;
        private InputActionMap _camera;
        private bool _cameraWasEnabled;
        private bool _canRestart;
        private bool _canReturn;
        private bool _canBack;
        private bool _newcomers;
        private bool _tooFew;
        private int _selectAtFrame = -1;
        private Texture2D _exitTexture;
        private Image _shade;
        private ShapeCanvas _acts;
        private readonly System.Collections.Generic.List<Behaviour> _hidden = new System.Collections.Generic.List<Behaviour>();

        /// <summary>出しているか。</summary>
        public bool IsOpen => _panel != null && _panel.activeSelf;

        public MenuOption Rematch => _rematch;
        public MenuOption CharacterSelect => _characterSelect;
        public MenuOption MainMenu => _menu;

        /// <summary>3 つ目の項目（ネットワーク対戦では BACK ROOM、ほかでは MAIN MENU）。</summary>
        public MenuOption BackRoom => _menu;

        /// <summary>右上の EXIT（ネットワーク対戦だけ出す）。</summary>
        public MenuOption Exit => _exit;

        /// <summary>下に出している文（ホストを待つ、など。テスト用）。</summary>
        public string Note => _note != null ? _note.text : string.Empty;

        private void Awake()
        {
            _target = _controls as IMatchControls;
            if (_target == null || _hud == null || _panel == null || _rematch == null || _characterSelect == null || _menu == null)
            {
                Debug.LogError($"{name}: 試合を進める側（IMatchControls）・結果の表示・画面・項目のどれかが設定されていません", this);
                enabled = false;
                return;
            }
            _camera = _inputActions != null ? _inputActions.FindActionMap("Camera", throwIfNotFound: false) : null;
            _vote = _controls as IRematchVote;
            _social = _controls as ISocialFeed;
            if (_social != null && _note != null)
            {
                // エモートの操作の案内（案内の文の下に小さく。シーンを作り直さずに、案内の文を写して作る）。
                _emoteHint = Instantiate(_note, _note.transform.parent);
                _emoteHint.name = "EmoteHint";
                _emoteHint.fontSize = 18;
                _emoteHint.text = string.Empty;
                var hintRect = (RectTransform)_emoteHint.transform;
                hintRect.anchoredPosition = new Vector2(0f, 14f);
                hintRect.sizeDelta = new Vector2(hintRect.sizeDelta.x, 28f);
            }
            _rematch.Clicked.AddListener(() =>
            {
                if (_target.CanRestart)
                {
                    _target.Restart();
                }
                else if (_vote != null && _vote.CanVoteRematch)
                {
                    // ホストでない人は「もう一回」に投票する（もう一度押すと取り消す）。全員がそろうと自動で再戦する。
                    _vote.VoteRematch(!_vote.VotedRematch);
                }
            });
            _characterSelect.Clicked.AddListener(() =>
            {
                if (_target.CanReturnToCharacterSelect)
                {
                    _target.ReturnToCharacterSelect();
                }
            });
            _menu.Clicked.AddListener(() =>
            {
                if (!_target.HasRoom)
                {
                    _target.Quit();
                }
                else if (_target.CanBackToRoom)
                {
                    _target.BackToRoom();
                }
            });
            if (_exit != null)
            {
                _exit.Clicked.AddListener(() => _target.Quit());
                _exit.gameObject.SetActive(false);
                if (_exitIcon != null)
                {
                    _exitTexture = GuideIcons.Exit(96, Color.white);
                    _exitIcon.texture = _exitTexture;
                }
            }
            CreateShade();
            foreach (MenuOption option in new[] { _rematch, _characterSelect, _menu, _exit })
            {
                if (option != null)
                {
                    option.SetRecede(false);
                }
            }
            _panel.SetActive(false);
        }

        // 背景を暗くする面（項目の後ろ。シーンを作り直さずに、起動時に作る）。
        private void CreateShade()
        {
            var shade = new GameObject("Shade", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            shade.transform.SetParent(_panel.transform, false);
            shade.transform.SetAsFirstSibling();
            var rect = (RectTransform)shade.transform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            // 画面の端に細い明るい線が残らないよう、少しはみ出す。
            rect.offsetMin = new Vector2(-4f, -4f);
            rect.offsetMax = new Vector2(4f, 4f);
            _shade = shade.GetComponent<Image>();
            _shade.raycastTarget = false;
            _shade.color = Color.clear;
            // 結果の後ろの絵（ResultAct。docs/15 6.80）。暗い面の上、項目の後ろ。
            _acts = ShapeCanvas.Create(_panel.transform, "Acts", (b, width) => _hud.Results.PaintAct(b, width));
        }

        // 後ろの絵を描き直す。画面を覆うまでは、項目も隠すように手前へ。
        private void UpdateActs()
        {
            bool shown = !TimeAttack;
            if (_acts.gameObject.activeSelf != shown)
            {
                _acts.gameObject.SetActive(shown);
            }
            if (_hud.Results.Age < Shapes.ResultAct.Covered)
            {
                _acts.transform.SetAsLastSibling();
            }
            else if (_acts.transform.GetSiblingIndex() != 1)
            {
                _acts.transform.SetSiblingIndex(1);
            }
            _acts.Repaint();
        }

        // タイムアタックの結果か（結果の表ではなく、TimeAttackHud が描く）。
        private bool TimeAttack => _target is Airerage.Runtime.Simulation.ITimeAttackFeed feed && feed.TimeAttack != null;

        /// <summary>項目の後ろの暗い面の濃さ（テスト用）。</summary>
        public float ShadeAlpha => _shade != null ? _shade.color.a : 0f;

        // 暗い面は結果の表（ResultsView）と同じ時間で濃くする。タイムアタックの結果（TimeAttackHud）は背景を暗くしない。
        private void UpdateShade()
        {
            Color shade = ResultsView.Shade;
            shade.a *= TimeAttack ? 0f : _hud.Results.ShadeAmount;
            _shade.color = shade;
        }

        private void OnDestroy()
        {
            if (_exitTexture != null)
            {
                Destroy(_exitTexture);
            }
        }

        private void Start()
        {
            _pause = FindFirstObjectByType<PauseMenu>();
        }

        private void OnDisable()
        {
            if (IsOpen)
            {
                Close();
            }
        }

        private void Update()
        {
            bool show = _hud.ShowingResults;
            if (show && !IsOpen)
            {
                Open();
            }
            else if (!show && IsOpen)
            {
                Close();
            }
            if (!show)
            {
                return;
            }
            UpdateShade();
            UpdateActs();
            RefreshAvailability();
            if (_exitIcon != null && _exit != null && _exit.LabelText != null)
            {
                _exitIcon.color = _exit.LabelText.color;
            }
            bool paused = _pause != null && _pause.IsOpen;
            UpdateEmotes(paused);
            UpdatePage(paused);
            if (paused || EventSystem.current == null)
            {
                return;
            }
            GameObject selected = EventSystem.current.currentSelectedGameObject;
            if ((_selectAtFrame >= 0 && Time.frameCount >= _selectAtFrame) || selected == null || !selected.activeInHierarchy
                || (selected.GetComponent<Selectable>() is Selectable current && !current.interactable))
            {
                _selectAtFrame = -1;
                FirstAvailable().SelectQuietly();
            }
        }

        // 遊んでいるモードのイメージカラー（ネットワーク対戦・シングルモード・ローカル対戦）。
        private Color ModeAccent()
        {
            if (_target.HasRoom)
            {
                return MenuAccents.Network;
            }
            if (_target is Airerage.Runtime.Simulation.IReplayFeed)
            {
                return MenuAccents.Single;
            }
            Airerage.Runtime.Flow.GameFlow flow = FindFirstObjectByType<Airerage.Runtime.Flow.GameFlow>();
            return flow != null && (flow.LocalSingle || flow.LocalTimeAttack) ? MenuAccents.Single : MenuAccents.Local;
        }

        /// <summary>結果の案内の文字の色（テスト用）。</summary>
        public Color NoteColor => _note != null ? _note.color : Color.clear;

        /// <summary>結果を出している間に止めている表示の数（テスト用）。</summary>
        public int HiddenCount => _hidden.Count;

        private void Open()
        {
            PauseMenu.EnsureEventSystem();
            _hud.Results.ShadeByMenu = true;
            _panel.SetActive(true);
            UpdateShade();
            UpdateActs();
            foreach (Behaviour hud in _hideDuringResults)
            {
                if (hud != null && hud.enabled)
                {
                    hud.enabled = false;
                    _hidden.Add(hud);
                }
            }
            _canRestart = !_target.CanRestart;
            _canReturn = !_target.CanReturnToCharacterSelect;
            _canBack = !CanBack;
            // リプレイ（docs/23 T10-10）は、見直す（WATCH AGAIN）とリプレイの一覧へ（REPLAYS）。キャラクター選択はない。
            bool replay = _target is Airerage.Runtime.Simulation.IReplayFeed;
            _menu.SetLabel(_target.HasRoom ? "BACK ROOM" : replay ? "REPLAYS" : "MAIN MENU");
            // タイムアタック（docs/23 T10-8）は再戦ではなくやり直し。
            _rematch.SetLabel(replay ? "WATCH AGAIN" : TimeAttack ? "RETRY" : "REMATCH");
            _characterSelect.gameObject.SetActive(!replay);
            // 案内の文字は、遊んでいるモードのイメージカラー（以前は水色。2026-11-08 のユーザーの要望）。
            AccentTint.Apply(_panel.transform, ModeAccent());
            if (_exit != null)
            {
                // ローカル対戦とシングルモードは 3 つ目の MAIN MENU で抜けられるので、出さない。
                _exit.gameObject.SetActive(_target.HasRoom);
            }
            RefreshAvailability();
            // ボタンは、1 位の札（タイムアタックは時間）が叩きつけられた後に、下から 1 つずつ滑り込む（選ぶのは次のフレームからできる）。
            int shown = 0;
            foreach (MenuOption item in new[] { _rematch, _characterSelect, _menu })
            {
                if (item.gameObject.activeSelf)
                {
                    item.Enter(ResultAct.Impact + 0.04f + 0.05f * shown++, new Vector2(-40f, -130f));
                }
            }
            // 試合の最後の操作（押しっぱなしの決定のボタンなど）で、そのまま押さないよう、項目を選ぶのは次のフレーム。
            EventSystem.current.SetSelectedGameObject(null);
            _selectAtFrame = Time.frameCount + 1;
            if (_camera != null)
            {
                _cameraWasEnabled = _camera.enabled;
                _camera.Disable();
            }
        }

        // 結果のページ（順位・データの表。docs/23 6.30）: Tab・E ／ RB で次、Q ／ LB で前。項目の選択（矢印・十字キー）とは別のキーにする。
        private void UpdatePage(bool paused)
        {
            if (paused)
            {
                return;
            }
            Keyboard keyboard = Keyboard.current;
            Gamepad gamepad = Gamepad.current;
            int step = 0;
            if ((keyboard != null && (keyboard.tabKey.wasPressedThisFrame || keyboard.eKey.wasPressedThisFrame))
                || (gamepad != null && gamepad.rightShoulder.wasPressedThisFrame))
            {
                step = 1;
            }
            else if ((keyboard != null && keyboard.qKey.wasPressedThisFrame) || (gamepad != null && gamepad.leftShoulder.wasPressedThisFrame))
            {
                step = -1;
            }
            if (step != 0)
            {
                _hud.Results.Turn(step);
                UiSounds.Find()?.Play(SoundId.UiMove);
            }
        }

        // エモート（U-2）: キーボードの 1〜4、ゲームパッドは Y を押しながら十字キー（上 HI・右 NICE・下 GG・左 THANKS）。Y を押している
        // 間は、十字キーで項目が動かないように選択の移動を止める。
        private void UpdateEmotes(bool paused)
        {
            bool usable = !paused && _social != null && _social.CommsAvailable && _social.InMatch;
            if (_emoteHint != null)
            {
                _emoteHint.text = usable ? Loc.T("EMOTE: 1-4 / HOLD Y + D-PAD", "エモート: 1〜4 ／ Y＋十字キー") : string.Empty;
            }
            Gamepad gamepad = Gamepad.current;
            bool layer = usable && gamepad != null && gamepad.buttonNorth.isPressed;
            SetEmoteLayer(layer);
            if (!usable)
            {
                return;
            }
            int emote = -1;
            Keyboard keyboard = Keyboard.current;
            if (keyboard != null)
            {
                emote = keyboard.digit1Key.wasPressedThisFrame || keyboard.numpad1Key.wasPressedThisFrame ? 0
                    : keyboard.digit2Key.wasPressedThisFrame || keyboard.numpad2Key.wasPressedThisFrame ? 1
                    : keyboard.digit3Key.wasPressedThisFrame || keyboard.numpad3Key.wasPressedThisFrame ? 2
                    : keyboard.digit4Key.wasPressedThisFrame || keyboard.numpad4Key.wasPressedThisFrame ? 3 : -1;
            }
            if (emote < 0 && layer)
            {
                emote = gamepad.dpad.up.wasPressedThisFrame ? (int)EmoteId.Hello
                    : gamepad.dpad.right.wasPressedThisFrame ? (int)EmoteId.Nice
                    : gamepad.dpad.down.wasPressedThisFrame ? (int)EmoteId.GoodGame
                    : gamepad.dpad.left.wasPressedThisFrame ? (int)EmoteId.Thanks : -1;
            }
            if (emote >= 0)
            {
                // 速すぎるときは送らない（回数の制限。セッションが確かめる）。
                _social.SendEmote((EmoteId)emote);
            }
        }

        private void SetEmoteLayer(bool on)
        {
            if (on == _emoteLayer)
            {
                return;
            }
            _emoteLayer = on;
            NavigationGate gate = NavigationGate.Current;
            if (gate == null)
            {
                return;
            }
            if (on)
            {
                gate.Hold(this);
            }
            else
            {
                gate.Release(this);
            }
        }

        private void Close()
        {
            SetEmoteLayer(false);
            if (_emoteHint != null)
            {
                _emoteHint.text = string.Empty;
            }
            _panel.SetActive(false);
            foreach (Behaviour hud in _hidden)
            {
                if (hud != null)
                {
                    hud.enabled = true;
                }
            }
            _hidden.Clear();
            _selectAtFrame = -1;
            if (_camera != null && _cameraWasEnabled)
            {
                _camera.Enable();
            }
            if (EventSystem.current != null && EventSystem.current.currentSelectedGameObject != null
                && EventSystem.current.currentSelectedGameObject.transform.IsChildOf(_panel.transform))
            {
                EventSystem.current.SetSelectedGameObject(null);
            }
        }

        // 押せるかが変わったときだけ札を書き直す（ホストが抜けた、など）。
        private void RefreshAvailability()
        {
            bool canRestart = _target.CanRestart;
            bool canReturn = _target.CanReturnToCharacterSelect;
            bool canBack = CanBack;
            bool newcomers = _target.NewcomersWaiting;
            bool tooFew = _target.TooFewPlayers;
            string voteState = VoteState();
            bool voted = _vote != null && _vote.VotedRematch;
            bool votable = _vote != null && _vote.CanVoteRematch;
            if (canRestart == _canRestart && canReturn == _canReturn && canBack == _canBack && newcomers == _newcomers && tooFew == _tooFew
                && voteState == _voteState && voted == _voted && votable == _votable)
            {
                return;
            }
            _voteState = voteState;
            _voted = voted;
            _votable = votable;
            _tooFew = tooFew;
            _canRestart = canRestart;
            _canReturn = canReturn;
            _canBack = canBack;
            _newcomers = newcomers;
            // 押せない理由は札の中ではなく（長い名前と重なる）、下の文に出す。
            bool canVote = !canRestart && _vote != null && _vote.CanVoteRematch;
            if (_target.HasRoom && _vote != null)
            {
                // ホストでない人は、再戦の項目で投票する（A-11）。
                _rematch.SetLabel(canVote ? (_vote.VotedRematch ? "CANCEL VOTE" : "VOTE REMATCH") : "REMATCH");
            }
            _rematch.SetAvailable(canRestart || canVote);
            _characterSelect.SetAvailable(canReturn);
            _menu.SetAvailable(canBack);
            if (_note != null)
            {
                // 再戦できるのに戻れないのは、試合のシーンを直接再生したとき（ゲームの流れがない）。
                _note.text = tooFew && canBack
                    ? Loc.T("NOT ENOUGH PLAYERS. RETURN TO THE WAITING ROOM", "人数が足りません。待機所に戻ってください")
                    : newcomers && canBack
                    ? Loc.T("A NEW PLAYER IS WAITING. RETURN TO THE WAITING ROOM", "参加待ちのプレイヤーがいます。待機所に戻ってください")
                    : voteState.Length > 0
                    ? voteState
                    : _target.HasRoom && !canBack && canVote
                    ? Loc.T("VOTE FOR A REMATCH OR WAIT FOR THE HOST", "再戦に投票できます。次の操作はホストが選択します")
                    : _target.HasRoom && !canBack
                    ? Loc.T("WAITING FOR THE HOST", "ホストの選択を待っています")
                    : !canRestart && !canReturn
                    ? Loc.T("WAITING FOR THE HOST", "ホストの選択を待っています")
                    : !canReturn && !(_target is Airerage.Runtime.Simulation.IReplayFeed)
                    ? Loc.T("CHARACTER SELECT: START FROM THE MAIN MENU (APP SCENE)", "キャラクター選択はメインメニュー（App のシーン）から")
                    : string.Empty;
            }
        }

        // 再戦の投票の様子の文（投票がなければ空）。カウントダウンは秒が変わるたびに書き直す。
        private string VoteState()
        {
            if (_vote == null || _vote.RematchVoters <= 0)
            {
                return string.Empty;
            }
            if (_vote.RematchCountdown >= 0f)
            {
                int seconds = Mathf.CeilToInt(_vote.RematchCountdown);
                return Loc.T($"REMATCH IN {seconds}", $"{seconds}秒後に再戦します");
            }
            if (_vote.RematchVotes <= 0)
            {
                return string.Empty;
            }
            string count = $"{_vote.RematchVotes}/{_vote.RematchVoters}";
            // ホストには、投票を流す方法も出す（ほかの項目を選べば投票は流れる）。
            return _target.CanRestart
                ? Loc.T($"REMATCH VOTES {count}. CHOOSE ANOTHER OPTION TO CANCEL", $"再戦の投票 {count}　ほかの項目を選ぶとキャンセル")
                : Loc.T($"REMATCH VOTES {count}", $"再戦の投票 {count}");
        }

        // 3 つ目の項目を押せるか（MAIN MENU はいつも、BACK ROOM はホストだけ）。
        private bool CanBack => !_target.HasRoom || _target.CanBackToRoom;

        private MenuOption FirstAvailable()
        {
            if (_rematch.Button.interactable)
            {
                return _rematch;
            }
            return _characterSelect.Button.interactable ? _characterSelect : _menu;
        }
    }
}
