using System;
using System.Collections.Generic;
using Airerage.Runtime.Audio;
using Airerage.Runtime.Presentation;
using Airerage.Runtime.Settings;
using Airerage.Runtime.Social;
using Airerage.Runtime.UI;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Airerage.Net
{
    /// <summary>
    /// 待機所の定型文（U-9）とエモート（U-2）（docs/23 T10-21）。左下に最近のやり取り（3 行）と CHAT の札、T ／ Y か札のクリックで定型文の
    /// 一覧を開く。一覧は上の段がエモート 4 つ（左右で選ぶ）、その下に定型文 8 つ（1〜8 のキーでもすぐ送る）、いちばん下が「ほかの人の
    /// やり取りを出す」の切り替え。Rocket League のクイックチャットのように、決まった文だけを送るので、言葉の行き違いや荒れた言葉が
    /// 出ない。開いている間は、待機所の札の選択とクリックを止める（後ろの札を押さないように）。OnlineMenu が Update と OnGUI で呼ぶ。
    /// </summary>
    public sealed class WaitingRoomComms
    {
        /// <summary>左下に出す最近のやり取りの行の数。</summary>
        public const int LogLines = 3;

        /// <summary>行を出しておく秒数（最後の 1 秒で薄くなる）。</summary>
        public const float LogSeconds = 14f;

        // 一覧の行: 0 がエモートの段、1〜8 が定型文、9 が切り替え。
        private const int EmoteRow = 0;
        private const int ToggleRow = CommsCatalog.Phrases + 1;
        private const int Rows = ToggleRow + 1;

        // 1920×1080 の画面の座標で置く（画面の高さに合わせて拡大する）。
        private const float Left = 112f;
        private static readonly Rect ChatButton = new Rect(Left, 958f, 250f, 46f);
        private const float LogBottom = 948f;
        private const float LogLineHeight = 30f;
        private const float PopupWidth = 620f;
        private const float RowHeight = 34f;

        private static readonly Color Panel = new Color(0.07f, 0.08f, 0.11f, 0.95f);

        private readonly UnityEngine.Object _owner;
        private bool _open;
        private int _row = 1;
        private int _emote;
        private int _heardSerial;
        private GraphicRaycaster _raycaster;
        private GraphicRaycaster _lastRaycaster;
        private bool _raycasterWasEnabled;
        // 閉じた後も、そのフレームの間は選択の移動と決定を止めておく（閉じた Esc ／ B が、待機所の「戻る」にならないように）。
        private int _releaseAfterFrame = -1;
        private GUIStyle _text;
        private GUIStyle _small;
        private GUIStyle _center;

        public WaitingRoomComms(UnityEngine.Object owner)
        {
            _owner = owner;
        }

        /// <summary>定型文の一覧を開いているか。</summary>
        public bool IsOpen => _open;

        /// <summary>一覧で選んでいる行（テスト用。0 がエモート、1〜8 が定型文、9 が切り替え）。</summary>
        public int Row => _row;

        /// <summary>
        /// 毎フレーム呼ぶ。active は待機所を出しているか（出していなければ一覧を閉じる）。raycaster は待機所のキャンバスのクリックの判定
        /// （一覧を開いている間は止める）。
        /// </summary>
        public void Update(OnlineSession session, bool active, GraphicRaycaster raycaster)
        {
            _lastRaycaster = raycaster;
            if (_releaseAfterFrame >= 0 && Time.frameCount > _releaseAfterFrame)
            {
                _releaseAfterFrame = -1;
                ReleaseGate();
            }
            bool usable = active && session != null && session.CommsAvailable && session.State == OnlineSession.SessionState.Lobby;
            if (!usable)
            {
                Close();
                _heardSerial = LatestSerial(session);
                return;
            }
            PlaySounds(session);
            if (TextFieldFocused())
            {
                return;
            }
            Keyboard keyboard = Keyboard.current;
            Gamepad gamepad = Gamepad.current;
            bool toggle = (keyboard != null && keyboard.tKey.wasPressedThisFrame) || (gamepad != null && gamepad.buttonNorth.wasPressedThisFrame);
            if (!_open)
            {
                if (toggle)
                {
                    Open(raycaster);
                }
                return;
            }
            bool close = toggle || (keyboard != null && keyboard.escapeKey.wasPressedThisFrame) || (gamepad != null && gamepad.buttonEast.wasPressedThisFrame);
            if (close)
            {
                Close(holdThisFrame: true);
                return;
            }
            int vertical = 0;
            int horizontal = 0;
            bool submit = false;
            if (keyboard != null)
            {
                vertical += keyboard.downArrowKey.wasPressedThisFrame || keyboard.sKey.wasPressedThisFrame ? 1 : 0;
                vertical -= keyboard.upArrowKey.wasPressedThisFrame || keyboard.wKey.wasPressedThisFrame ? 1 : 0;
                horizontal += keyboard.rightArrowKey.wasPressedThisFrame || keyboard.dKey.wasPressedThisFrame ? 1 : 0;
                horizontal -= keyboard.leftArrowKey.wasPressedThisFrame || keyboard.aKey.wasPressedThisFrame ? 1 : 0;
                submit |= keyboard.enterKey.wasPressedThisFrame || keyboard.numpadEnterKey.wasPressedThisFrame || keyboard.spaceKey.wasPressedThisFrame;
                for (int i = 0; i < CommsCatalog.Phrases; i++)
                {
                    if (keyboard[(Key)((int)Key.Digit1 + i)].wasPressedThisFrame)
                    {
                        _row = 1 + i;
                        Send(session);
                        return;
                    }
                }
            }
            if (gamepad != null)
            {
                vertical += gamepad.dpad.down.wasPressedThisFrame ? 1 : 0;
                vertical -= gamepad.dpad.up.wasPressedThisFrame ? 1 : 0;
                horizontal += gamepad.dpad.right.wasPressedThisFrame ? 1 : 0;
                horizontal -= gamepad.dpad.left.wasPressedThisFrame ? 1 : 0;
                submit |= gamepad.buttonSouth.wasPressedThisFrame;
            }
            if (vertical != 0)
            {
                _row = (_row + vertical + Rows) % Rows;
                UiSounds.Find().Play(SoundId.UiMove);
            }
            if (horizontal != 0 && _row == EmoteRow)
            {
                _emote = (_emote + horizontal + CommsCatalog.Emotes) % CommsCatalog.Emotes;
                UiSounds.Find().Play(SoundId.UiMove);
            }
            if (submit)
            {
                Send(session);
            }
        }

        // 選んでいる行を送る（切り替えの行なら切り替える）。
        private void Send(OnlineSession session)
        {
            if (_row == ToggleRow)
            {
                CommsSettings.ShowOthers = !CommsSettings.ShowOthers;
                UiSounds.Find().Play(SoundId.UiConfirm);
                return;
            }
            bool sent = _row == EmoteRow ? session.SendEmote((EmoteId)_emote) : session.SendChat((ChatPhrase)(_row - 1));
            if (sent)
            {
                // 送ったら閉じる（続けて送るときは、もう一度開く）。決定のボタンが待機所の札を押さないよう、このフレームは止めておく。
                Close(holdThisFrame: true);
            }
        }

        private void Open(GraphicRaycaster raycaster)
        {
            _open = true;
            _row = 1;
            _releaseAfterFrame = -1;
            UiSounds.Find().Play(SoundId.UiConfirm);
            NavigationGate gate = NavigationGate.Current;
            gate?.Hold(_owner);
            _raycaster = raycaster;
            if (_raycaster != null)
            {
                _raycasterWasEnabled = _raycaster.enabled;
                _raycaster.enabled = false;
            }
        }

        /// <summary>一覧を閉じる（開いていなければ何もしない）。holdThisFrame なら、選択の移動と決定はこのフレームの後に戻す。</summary>
        public void Close(bool holdThisFrame = false)
        {
            if (!_open)
            {
                if (!holdThisFrame && _releaseAfterFrame >= 0)
                {
                    _releaseAfterFrame = -1;
                    ReleaseGate();
                }
                return;
            }
            _open = false;
            if (_raycaster != null)
            {
                _raycaster.enabled = _raycasterWasEnabled;
                _raycaster = null;
            }
            if (holdThisFrame)
            {
                _releaseAfterFrame = Time.frameCount;
                return;
            }
            ReleaseGate();
        }

        private void ReleaseGate()
        {
            NavigationGate gate = NavigationGate.Current;
            gate?.Release(_owner);
        }

        // 新しく届いた定型文とエモートの音（自分の送ったものも鳴らして、送れたことを知らせる）。
        private void PlaySounds(OnlineSession session)
        {
            IReadOnlyList<SocialEvent> events = session.CommsEvents;
            int newest = _heardSerial;
            bool chat = false;
            bool emote = false;
            for (int i = 0; i < events.Count; i++)
            {
                SocialEvent e = events[i];
                if (e.Serial <= _heardSerial)
                {
                    continue;
                }
                newest = Math.Max(newest, e.Serial);
                if (e.FromMatch || !CommsSettings.Shows(e, session.LocalPlayer))
                {
                    continue;
                }
                chat |= e.Kind == CommsKind.Chat;
                emote |= e.Kind == CommsKind.Emote;
            }
            _heardSerial = newest;
            if (chat)
            {
                UiSounds.Find().Play(SoundId.ChatBlip);
            }
            else if (emote)
            {
                UiSounds.Find().Play(SoundId.EmotePop);
            }
        }

        private static int LatestSerial(OnlineSession session)
        {
            if (session == null || session.CommsEvents.Count == 0)
            {
                return 0;
            }
            return session.CommsEvents[session.CommsEvents.Count - 1].Serial;
        }

        // 名前などの入力欄に入力している間は、T でチャットを開かない。
        private static bool TextFieldFocused()
        {
            GameObject selected = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
            return selected != null && selected.GetComponent<InputField>() is InputField field && field.isFocused;
        }

        /// <summary>
        /// OnGUI の中で呼ぶ。左下に最近のやり取りと CHAT の札、開いていれば一覧。slotAnchor は番号の人の札の右上（画面の座標。見えて
        /// いなければ null）で、その上にエモートの吹き出しを出す。colorOf は人の色。
        /// </summary>
        public void Draw(OnlineSession session, bool active, Func<int, Vector2?> slotAnchor, Func<int, Color> colorOf)
        {
            if (!active || session == null || !session.CommsAvailable || session.State != OnlineSession.SessionState.Lobby)
            {
                return;
            }
            Prepare();
            IReadOnlyList<SocialEvent> events = session.CommsEvents;
            // 札の上のエモートの吹き出し（画面の座標のまま）。
            for (int p = 0; p < OnlineSession.MaxPlayers; p++)
            {
                if (SocialHud.TryLatestEmote(events, p, false, session.LocalPlayer, out SocialEvent emote) && slotAnchor?.Invoke(p) is Vector2 anchor)
                {
                    SocialHud.DrawEmoteBubble(anchor, emote, Screen.height / 1080f);
                }
            }
            Matrix4x4 matrix = GUI.matrix;
            float scale = Screen.height / 1080f;
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
            DrawLog(events, session.LocalPlayer, colorOf);
            DrawChatButton(session);
            if (_open)
            {
                DrawPopup(session);
            }
            GUI.matrix = matrix;
        }

        private void DrawLog(IReadOnlyList<SocialEvent> events, int localPlayer, Func<int, Color> colorOf)
        {
            float y = LogBottom;
            int shown = 0;
            for (int i = events.Count - 1; i >= 0 && shown < LogLines; i--)
            {
                SocialEvent e = events[i];
                if (e.FromMatch || e.Kind == CommsKind.Ping || e.Age >= LogSeconds || !CommsSettings.Shows(e, localPlayer))
                {
                    continue;
                }
                float alpha = Mathf.Clamp01(LogSeconds - e.Age);
                string body = e.Kind == CommsKind.Chat ? CommsCatalog.PhraseText((ChatPhrase)e.Id) : CommsCatalog.EmoteText((EmoteId)e.Id);
                Color nameColor = colorOf != null ? colorOf(e.Player) : Color.white;
                y -= LogLineHeight;
                _text.fontSize = 19;
                float nameWidth = GameFonts.CalcSize(_text, new GUIContent(e.Name)).x;
                float bodyWidth = GameFonts.CalcSize(_text, new GUIContent(body)).x;
                var line = new Rect(Left, y, Mathf.Min(760f, nameWidth + bodyWidth + 44f), LogLineHeight - 3f);
                GUI.color = new Color(Panel.r, Panel.g, Panel.b, 0.78f * alpha);
                GUI.DrawTexture(line, Texture2D.whiteTexture);
                GUI.color = new Color(nameColor.r, nameColor.g, nameColor.b, alpha);
                GUI.DrawTexture(new Rect(line.x, line.y, 4f, line.height), Texture2D.whiteTexture);
                GUI.color = Color.white;
                GuidePlate.DrawText(new Rect(line.x + 12f, line.y, nameWidth + 4f, line.height), e.Name, _text, new Color(nameColor.r, nameColor.g, nameColor.b, alpha));
                Color bodyColor = e.Kind == CommsKind.Emote ? CommsCatalog.EmoteColor((EmoteId)e.Id) : Color.white;
                GuidePlate.DrawText(new Rect(line.x + 24f + nameWidth, line.y, bodyWidth + 8f, line.height), body, _text,
                    new Color(bodyColor.r, bodyColor.g, bodyColor.b, alpha));
                shown++;
            }
            GUI.color = Color.white;
        }

        private void DrawChatButton(OnlineSession session)
        {
            GUI.color = Panel;
            GUI.DrawTexture(ChatButton, Texture2D.whiteTexture);
            GUI.color = MenuAccents.Network;
            GUI.DrawTexture(new Rect(ChatButton.x, ChatButton.yMax - 3f, ChatButton.width, 3f), Texture2D.whiteTexture);
            GUI.color = Color.white;
            _center.fontSize = 20;
            GuidePlate.DrawText(ChatButton, Loc.T("CHAT  [T / Y]", "チャット  [T / Y]"), _center, Color.white);
            if (GUI.Button(ChatButton, GUIContent.none, GUIStyle.none) && !_open)
            {
                Open(_lastRaycaster);
            }
        }

        private void DrawPopup(OnlineSession session)
        {
            float height = 52f + RowHeight * Rows + 40f;
            var area = new Rect(Left, ChatButton.y - 10f - height, PopupWidth, height);
            GUI.color = Panel;
            GUI.DrawTexture(area, Texture2D.whiteTexture);
            GUI.color = MenuAccents.Network;
            GUI.DrawTexture(new Rect(area.x, area.y, area.width, 3f), Texture2D.whiteTexture);
            GUI.color = Color.white;
            _text.fontSize = 22;
            GuidePlate.DrawText(new Rect(area.x + 18f, area.y + 10f, area.width - 36f, 32f), Loc.T("QUICK CHAT", "定型文"), _text, MenuAccents.Network);
            float y = area.y + 52f;
            bool ready = session.CanSendComms(CommsKind.Chat);
            for (int row = 0; row < Rows; row++)
            {
                var rect = new Rect(area.x + 10f, y, area.width - 20f, RowHeight - 4f);
                bool selected = row == _row;
                bool hover = rect.Contains(Event.current.mousePosition);
                if (selected || hover)
                {
                    GUI.color = new Color(MenuAccents.Network.r, MenuAccents.Network.g, MenuAccents.Network.b, selected ? 0.32f : 0.16f);
                    GUI.DrawTexture(rect, Texture2D.whiteTexture);
                    GUI.color = Color.white;
                }
                if (row == EmoteRow)
                {
                    DrawEmoteRow(rect, session, selected);
                }
                else if (row == ToggleRow)
                {
                    _text.fontSize = 18;
                    string state = CommsSettings.ShowOthers ? "ON" : "OFF";
                    GuidePlate.DrawText(new Rect(rect.x + 12f, rect.y, rect.width - 24f, rect.height),
                        Loc.T($"SHOW OTHERS' CHAT & EMOTES: {state}", $"ほかのプレイヤーのチャット・エモート・ピン: {state}"), _text, new Color(0.78f, 0.82f, 0.9f));
                    if (GUI.Button(rect, GUIContent.none, GUIStyle.none))
                    {
                        _row = row;
                        Send(session);
                    }
                }
                else
                {
                    _text.fontSize = 20;
                    string label = $"{row}   {CommsCatalog.PhraseText((ChatPhrase)(row - 1))}";
                    GuidePlate.DrawText(new Rect(rect.x + 12f, rect.y, rect.width - 24f, rect.height), label, _text,
                        ready ? Color.white : new Color(1f, 1f, 1f, 0.45f));
                    if (GUI.Button(rect, GUIContent.none, GUIStyle.none))
                    {
                        _row = row;
                        Send(session);
                    }
                }
                y += RowHeight;
            }
            _small.fontSize = 15;
            GuidePlate.DrawText(new Rect(area.x + 18f, area.yMax - 34f, area.width - 36f, 26f),
                Loc.T("ENTER / A: SEND   ESC / B: CLOSE", "Enter ／ A: 送信   Esc ／ B: 閉じる"), _small, new Color(0.7f, 0.74f, 0.82f));
        }

        private void DrawEmoteRow(Rect rect, OnlineSession session, bool selected)
        {
            bool ready = session.CanSendComms(CommsKind.Emote);
            float cell = rect.width / CommsCatalog.Emotes;
            for (int i = 0; i < CommsCatalog.Emotes; i++)
            {
                var id = (EmoteId)i;
                var box = new Rect(rect.x + i * cell + 4f, rect.y + 2f, cell - 8f, rect.height - 4f);
                Color color = CommsCatalog.EmoteColor(id);
                bool chosen = selected && i == _emote;
                GUI.color = new Color(color.r, color.g, color.b, chosen ? 0.95f : 0.35f);
                GUI.DrawTexture(new Rect(box.x, box.yMax - 3f, box.width, 3f), Texture2D.whiteTexture);
                GUI.color = Color.white;
                _center.fontSize = 18;
                GuidePlate.DrawText(box, CommsCatalog.EmoteText(id), _center, ready ? (chosen ? color : Color.white) : new Color(1f, 1f, 1f, 0.45f));
                if (GUI.Button(box, GUIContent.none, GUIStyle.none))
                {
                    _row = EmoteRow;
                    _emote = i;
                    Send(session);
                }
            }
        }

        private void Prepare()
        {
            if (_text != null)
            {
                return;
            }
            _text = GameFonts.Use(new GUIStyle(GUI.skin.label) { fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleLeft, clipping = TextClipping.Overflow });
            _text.normal.textColor = Color.white;
            _small = GameFonts.Use(new GUIStyle(_text) { fontStyle = FontStyle.Normal });
            _center = GameFonts.Use(new GUIStyle(_text) { alignment = TextAnchor.MiddleCenter });
        }
    }
}
