using Airerage.Core.Items;
using Airerage.Runtime.Presentation;
using Airerage.Runtime.UI;
using Airerage.Runtime.UI.Shapes;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Airerage.Editor
{
    /// <summary>
    /// アイテムを選ぶ画面（ItemSelectScreen。ユーザーの要望、2026-11-05。docs/20_item_plan.md）を作る。ステージ選択と同じ形: 左にアイテムの札を
    /// 2 列に並べ（札の中の左に絵、右に名前）、札の左の外にバッグのキー（Z・X・C）の箱かチェックの箱、右にカーソルのアイテムの効果の
    /// ポップアップ（絵・名前・種類・説明）。
    /// 2026-11-05: 札はスクロールの中身（左。ホイール・ドラッグ・カーソルで動く）に入れ、パッシブとアクティブの見出しで分ける。初期アイテムでは
    /// いちばん上に RANDOM の札（チェックの箱）。札の位置は実行中に決める（ItemSelectScreen.Layout）。DONE はスクロールの下に固定。
    /// </summary>
    internal static class ItemSelectUiBuilder
    {
        private const float PlateWidth = 378f;
        private const float PlateHeight = 64f;
        private const float IconSize = 50f;
        // 紙の面の右の端（画面の幅に対する割合）。
        private const float PanelRight = 0.6f;
        private static readonly Vector2 ScrollPosition = new Vector2(36f, -190f);
        private static readonly Vector2 ScrollSize = new Vector2(920f, 690f);

        public static ItemSelectScreen Create(Transform canvas, InputActionAsset inputActions)
        {
            RectTransform panel = MenuUiBuilder.CreateFull(canvas, "ItemSelect");
            // 左はメインメニューと同じ白い背景（帯は入ってきた画面の色。AccentTint）、見出しは黒（2026-11-08）。
            AccentTint.Mark(MenuUiBuilder.CreateWhitePanel(panel, "Side", Vector2.zero, new Vector2(PanelRight, 1f), "ITEMS", MenuUiBuilder.Accent));
            Text title = MenuUiBuilder.StyleTitle(MenuUiBuilder.CreateText(panel, "Title", "START ITEMS", 64, FontStyle.BoldAndItalic, TextAnchor.UpperLeft,
                new Vector2(0f, 1f), new Vector2(90f, -50f), new Vector2(1200f, 90f), MenuUiBuilder.Ink, false), MenuUiBuilder.Accent);
            // 案内は、見出しとスクロールの上の端のちょうど間（2026-11-06）。
            Text note = AccentTint.MarkOnWhite(MenuUiBuilder.CreateText(panel, "Note", string.Empty, 24, FontStyle.BoldAndItalic, TextAnchor.MiddleLeft,
                new Vector2(0f, 1f), new Vector2(MenuUiBuilder.TitleLeft, -148f), new Vector2(900f, 38f), MenuUiBuilder.Accent, false));
            note.font = GameFonts.JapaneseBold;
            // 札の左にキーとチェックの箱が並ぶ画面なので、カーソルのワイヤーは張らない（箱に重なる）。
            Object.DestroyImmediate(panel.GetComponentInChildren<WireCursor>(true).gameObject);

            RectTransform content = OnlineMenuUiBuilder.CreateScrollArea(panel, ScrollPosition, ScrollSize, out ScrollRect scroll, -1f, PanelRight);
            scroll.name = "ItemScroll";
            Text passiveHeader = CreateHeader(content, "PassiveHeader", "PASSIVE");
            Text activeHeader = CreateHeader(content, "ActiveHeader", "ACTIVE");
            MenuOption random = CreatePlate(content, "Random", "RANDOM");
            RawImage randomIcon = CreateIcon(random.transform);
            FlowSceneBuilder.CreateStageCheck(random.transform, out GameObject randomCheck, out GameObject randomMark);
            random.SetPinned((RectTransform)randomCheck.transform);
            // ドロップするアイテムの、すべてにチェック ／ すべて外す（2026-11-06）。
            MenuOption checkAll = CreatePlate(content, "CheckAll", "CHECK ALL");
            MenuOption uncheckAll = CreatePlate(content, "UncheckAll", "UNCHECK ALL");

            var options = new Object[ItemCatalog.Count];
            var keyBoxes = new Object[ItemCatalog.Count];
            var keys = new Object[ItemCatalog.Count];
            var checkBoxes = new Object[ItemCatalog.Count];
            var checkMarks = new Object[ItemCatalog.Count];
            var icons = new Object[ItemCatalog.Count];
            for (int i = 0; i < ItemCatalog.Count; i++)
            {
                ItemId id = ItemCatalog.At(i);
                MenuOption option = CreatePlate(content, $"Item{(int)id}", ItemTexts.Name(id));
                options[i] = option;
                icons[i] = CreateIcon(option.transform);
                CreateKey(option.transform, out GameObject box, out Text key);
                keyBoxes[i] = box;
                keys[i] = key;
                FlowSceneBuilder.CreateStageCheck(option.transform, out GameObject check, out GameObject mark);
                checkBoxes[i] = check;
                checkMarks[i] = mark;
                // 選んで札が右へ動いても、左のキーとチェックの箱は動かさない（押しやすいように。2026-11-06）。
                option.SetPinned((RectTransform)box.transform, (RectTransform)check.transform);
            }
            // DONE はスクロールの下に固定（いつでも見える）。
            MenuOption done = CreatePlate(panel, "Done", "DONE");
            ((RectTransform)done.transform).anchoredPosition = new Vector2(ScrollPosition.x + ItemSelectScreen.PlateLeft, ScrollPosition.y - ScrollSize.y - 16f);

            // 効果のポップアップ（右。カーソルの札の高さに動く）。
            var popupObject = new GameObject("Popup", typeof(RectTransform));
            popupObject.transform.SetParent(panel, false);
            var popup = (RectTransform)popupObject.transform;
            popup.anchorMin = popup.anchorMax = popup.pivot = new Vector2(0f, 1f);
            popup.anchoredPosition = new Vector2(1010f, -200f);
            popup.sizeDelta = new Vector2(860f, 330f);
            // 墨の札（文字の左の端は、札の傾きに合わせて行ごとにずらす）。
            var back = popupObject.AddComponent<SlantedPlate>();
            back.Configure(Skin.Lean, 0f, Skin.Ink, MenuUiBuilder.Accent);
            back.ConfigureBack(0.6f, new Vector2(-10f, -9f));
            back.SetBackNow(1f);
            back.raycastTarget = false;
            AccentTint.Mark(back);
            var popupIcon = new GameObject("Icon", typeof(RectTransform)).AddComponent<RawImage>();
            popupIcon.transform.SetParent(popup, false);
            popupIcon.rectTransform.anchorMin = popupIcon.rectTransform.anchorMax = popupIcon.rectTransform.pivot = new Vector2(0f, 1f);
            popupIcon.rectTransform.anchoredPosition = new Vector2(124f, -26f);
            popupIcon.rectTransform.sizeDelta = new Vector2(150f, 150f);
            Text popupName = MenuUiBuilder.CreateText(popup, "Name", string.Empty, 40, FontStyle.BoldAndItalic, TextAnchor.MiddleLeft,
                new Vector2(0f, 1f), new Vector2(296f, -34f), new Vector2(520f, 60f), Color.white, false);
            popupName.font = GameFonts.JapaneseBold;
            popupName.resizeTextForBestFit = true;
            popupName.resizeTextMinSize = 24;
            popupName.resizeTextMaxSize = 40;
            Text popupKind = AccentTint.Mark(MenuUiBuilder.CreateText(popup, "Kind", string.Empty, 24, FontStyle.Bold, TextAnchor.MiddleLeft,
                new Vector2(0f, 1f), new Vector2(276f, -98f), new Vector2(520f, 40f), MenuUiBuilder.Accent, false));
            popupKind.font = GameFonts.JapaneseBold;
            Text description = MenuUiBuilder.CreateText(popup, "Description", string.Empty, 25, FontStyle.Bold, TextAnchor.UpperLeft,
                new Vector2(0f, 1f), new Vector2(70f, -196f), new Vector2(700f, 120f), Color.white, false);
            description.horizontalOverflow = HorizontalWrapMode.Wrap;
            description.font = GameFonts.JapaneseBold;
            description.gameObject.AddComponent<LineBreakText>();
            description.gameObject.AddComponent<LineLean>();
            popupObject.SetActive(false);

            MenuUiBuilder.CreateHint(panel, "↑↓←→: select     Wheel: scroll     Enter / A: choose     Esc / B: done", "↑↓←→:選択　　ホイール:スクロール　　Enter ／ A: 選択・解除　　Esc ／ B: 完了");

            var screen = panel.gameObject.AddComponent<ItemSelectScreen>();
            SandboxWireSceneBuilder.SetReferenceArray(screen, "_options", options);
            SandboxWireSceneBuilder.SetReferenceArray(screen, "_keyBoxes", keyBoxes);
            SandboxWireSceneBuilder.SetReferenceArray(screen, "_keys", keys);
            SandboxWireSceneBuilder.SetReferenceArray(screen, "_checkBoxes", checkBoxes);
            SandboxWireSceneBuilder.SetReferenceArray(screen, "_checkMarks", checkMarks);
            SandboxWireSceneBuilder.SetReferenceArray(screen, "_icons", icons);
            SandboxWireSceneBuilder.SetReference(screen, "_random", random);
            SandboxWireSceneBuilder.SetReference(screen, "_checkAll", checkAll);
            SandboxWireSceneBuilder.SetReference(screen, "_uncheckAll", uncheckAll);
            SandboxWireSceneBuilder.SetReference(screen, "_randomCheck", randomCheck);
            SandboxWireSceneBuilder.SetReference(screen, "_randomMark", randomMark);
            SandboxWireSceneBuilder.SetReference(screen, "_randomIcon", randomIcon);
            SandboxWireSceneBuilder.SetReference(screen, "_content", content);
            SandboxWireSceneBuilder.SetReference(screen, "_scroll", scroll);
            SandboxWireSceneBuilder.SetReference(screen, "_passiveHeader", passiveHeader);
            SandboxWireSceneBuilder.SetReference(screen, "_activeHeader", activeHeader);
            SandboxWireSceneBuilder.SetReference(screen, "_done", done);
            SandboxWireSceneBuilder.SetReference(screen, "_title", title);
            SandboxWireSceneBuilder.SetReference(screen, "_note", note);
            SandboxWireSceneBuilder.SetReference(screen, "_popup", popup);
            SandboxWireSceneBuilder.SetReference(screen, "_popupIcon", popupIcon);
            SandboxWireSceneBuilder.SetReference(screen, "_popupName", popupName);
            SandboxWireSceneBuilder.SetReference(screen, "_popupKind", popupKind);
            SandboxWireSceneBuilder.SetReference(screen, "_popupDescription", description);
            SandboxWireSceneBuilder.SetReference(screen, "_inputActions", inputActions);
            panel.gameObject.SetActive(false);
            return screen;
        }

        // 区切りの見出し（PASSIVE ／ ACTIVE。水色の斜めの文字と下の線）。位置は実行中に決める。
        private static Text CreateHeader(RectTransform content, string name, string label)
        {
            Text header = AccentTint.MarkOnWhite(MenuUiBuilder.CreateText(content, name, label, 28, FontStyle.BoldAndItalic, TextAnchor.MiddleLeft, new Vector2(0f, 1f),
                Vector2.zero, new Vector2(820f, 40f), MenuUiBuilder.Accent, false));
            header.rectTransform.pivot = new Vector2(0f, 1f);
            header.font = GameFonts.JapaneseBold;
            // 左に「//」の印（D-92 の T7。2026-11-09）。
            MenuUiBuilder.MarkHeader(header, MenuUiBuilder.Accent);
            Image line = AccentTint.Mark(MenuUiBuilder.CreateFill(header.rectTransform, "Line", MenuUiBuilder.Accent,
                new Vector2(0f, 0f), new Vector2(1f, 0f)));
            line.rectTransform.offsetMin = new Vector2(0f, -4f);
            line.rectTransform.offsetMax = new Vector2(0f, 0f);
            return header;
        }

        // アイテムの札（2 列。位置は実行中に決める）。名前は絵の右（日本語も出せる字体）。
        private static MenuOption CreatePlate(RectTransform parent, string name, string label)
        {
            MenuOption option = MenuUiBuilder.CreateMenuItem(parent, name, label, new Vector2(0f, 1f), Vector2.zero, new Vector2(PlateWidth, PlateHeight));
            Text text = option.LabelText;
            text.fontSize = 22;
            text.font = GameFonts.JapaneseBold;
            text.rectTransform.anchoredPosition += new Vector2(IconSize + 4f, 0f);
            text.rectTransform.sizeDelta = new Vector2(PlateWidth - IconSize - 62f, PlateHeight);
            // 長い名前（アルティメットブースター極）も札に収める（折り返しを許すと、大きさを合わせる機能が 1 行に収まるまで縮める）。
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Truncate;
            text.resizeTextForBestFit = true;
            text.resizeTextMinSize = 14;
            text.resizeTextMaxSize = 22;
            option.Button.navigation = new Navigation { mode = Navigation.Mode.Automatic };
            return option;
        }

        // 札の中の左のアイテムの絵。
        private static RawImage CreateIcon(Transform plate)
        {
            var icon = new GameObject("Icon", typeof(RectTransform)).AddComponent<RawImage>();
            icon.transform.SetParent(plate, false);
            RectTransform rect = icon.rectTransform;
            rect.anchorMin = rect.anchorMax = new Vector2(0f, 0.5f);
            rect.pivot = new Vector2(0f, 0.5f);
            rect.anchoredPosition = new Vector2(PlateHeight * Skin.Lean + 14f, 0f);
            rect.sizeDelta = new Vector2(IconSize, IconSize);
            icon.raycastTarget = false;
            return icon;
        }

        // 札の左の外の、入るバッグのキー（水色の箱に黒い文字。選んだときだけ出す）。
        private static void CreateKey(Transform plate, out GameObject box, out Text key)
        {
            box = new GameObject("Key", typeof(RectTransform));
            box.transform.SetParent(plate, false);
            var rect = (RectTransform)box.transform;
            rect.anchorMin = rect.anchorMax = new Vector2(0f, 0.5f);
            rect.pivot = new Vector2(1f, 0.5f);
            rect.anchoredPosition = new Vector2(-6f, 0f);
            rect.sizeDelta = new Vector2(56f, 44f);
            var plateBox = box.AddComponent<SlantedPlate>();
            plateBox.Configure(Skin.Lean, 4f, MenuUiBuilder.Accent, Skin.Ink);
            AccentTint.Mark(plateBox);
            key = MenuUiBuilder.CreateText(rect, "Text", "Z", 26, FontStyle.Bold, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), Vector2.zero,
                new Vector2(46f, 46f), Skin.Ink, false);
            key.resizeTextForBestFit = true;
            key.resizeTextMinSize = 12;
            key.resizeTextMaxSize = 26;
            box.SetActive(false);
        }
    }
}
