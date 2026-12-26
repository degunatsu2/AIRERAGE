using Airerage.Runtime.Data;
using Airerage.Runtime.Simulation;
using Airerage.Runtime.UI;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Airerage.Editor
{
    /// <summary>
    /// キャラクター選択の画面を作る（D-95 の L3 × G1。2026-11-14 のユーザーの決定）。基準の画面の大きさは 1920×1080（横に長い画面・
    /// 16:10 でも重ならないように、左の一覧は画面の左の真ん中、右の大きな表示は右の真ん中、プレイヤーの札は右下を基準に置く）:
    /// - 左: メインメニューと同じ白い背景（右の端が境目。縫い目とぼかし。帯はカーソルのキャラクターの位置で左右へ動き、色は画面の
    ///   イメージカラー）に、見出し・ローカル対戦の設定の行・キャラクターの名前の札のまっすぐな縦の一覧（札の左の縁は見出しの 1 文字目の線。
    ///   最後は RANDOM）と人ごとのカーソル。札はメインメニューの札と同じ演出（W16 の説明を除く。画面が選ぶ MenuOption）。
    /// - 右（後ろは試合の画面のまま）: 右の同じ縦の線に右寄せで、上から名前（白にキャラクターの色の縁取り）とハッシュタグ、キャラクターの色の
    ///   菱形の上のロゴ、Q・E・R の技の名前の札（メインメニューの札と同じ演出）。ロゴの左に選んでいる人の番号と状態と知らせ。
    /// - 右下: プレイヤーの札（番号、機器か名前、ロゴ、名前、ハッシュタグ、状態）を同じ縦の線に右寄せで横に並べる（5 人以上は小さくして 2 段）。
    /// - 下からせり出す技の説明（F1 ／ Select。ふだんは隠す）。
    /// </summary>
    internal static class CharacterSelectUiBuilder
    {
        // 名前の札の大きさと間（まっすぐ縦に並べる）。
        private const float PlateWidth = 430f;
        // 名前の札の左の、顔かロゴの所の幅。
        private const float ArtWidth = 132f;
        private const float PlateHeight = 74f;
        private const float PlateStep = 86f;
        // 1 枚目の札の真ん中の高さ（画面の下から。基準の画面で）。
        private const float FirstPlateY = 863f;
        // 白い背景の幅（高さの真ん中で）。
        private const float PanelWidth = 700f;
        // 見出しの左（画面の左から）。札の左の縁は見出しの 1 文字目の線（見出しの左＋1。ステージ選択と同じ）。
        private const float TitleLeft = 92f;
        private const float PlateLeft = TitleLeft + 1f;
        // メインメニューの札と同じ、選んでいない札を下げた濃さ（白い背景の上）。
        private const float RecedeOnWhite = 0.82f;
        private static readonly Vector2 CornerSize = new Vector2(430f, 290f);
        // 操作の説明（2 行まで）の後ろの黒い帯の高さ。
        private const float HintStripHeight = 72f;
        // 右の大きな表示の大きさ（右の真ん中を基準に置く）と、右寄せの縦の線（表示の左下からの x。画面の右から 40。プレイヤーの札と同じ）。
        private static readonly Vector2 ShowcaseSize = new Vector2(1140f, 1080f);
        private const float RightAxis = 1100f;
        // 3D モデルの絵（右の表示の左下を基準に、体の真ん中の横の位置と、絵の大きさ。宙返りがはみ出さない幅）。
        private const float ModelCenterX = 268f;
        private static readonly Vector2 ModelSize = new Vector2(1140f, 1080f);
        // ロゴの菱形（対角線の半分）。菱形の右の角を縦の線に置く。ロゴは菱形の真ん中。
        private const float DiamondHalf = 160f;
        private static readonly Vector2 ArtCenter = new Vector2(RightAxis - DiamondHalf, 715f);
        private const float LogoSize = 240f;
        // 技の札（縦の線に右寄せ。上から Q・E・R）。
        private const float SkillWidth = 520f;
        private const float SkillHeight = 58f;
        private const float SkillTopY = 520f;
        private const float SkillStep = 68f;
        private const float SkillShift = 14f;
        // 白い背景の上の注意の文の色（濃い赤）。
        private static readonly Color WarningOnWhite = new Color(0.78f, 0.1f, 0.16f, 1f);

        // 枠の幅に収まらない文は、1 行（または改行どおり）のまま字を小さくして収める。
        private static void FitInWidth(Text text, int maxSize)
        {
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Truncate;
            text.resizeTextForBestFit = true;
            text.resizeTextMinSize = 14;
            text.resizeTextMaxSize = maxSize;
        }

        public static CharacterSelectScreen Create(Transform canvas, SkillPreview preview = null)
        {
            CharacterRoster roster = SandboxWireSceneBuilder.LoadOrCreateCharacterRoster(SandboxWireSceneBuilder.LoadOrCreateCharacterConfig());
            RectTransform panel = MenuUiBuilder.CreateFull(canvas, "CharacterSelect");
            // 後ろは試合の画面（G1）。文字が読みやすいように少しだけ暗くする。
            MenuUiBuilder.CreateFill(panel, "Dim", new Color(0f, 0f, 0f, 0.3f), Vector2.zero, Vector2.one);
            // 左の一覧の後ろの白い背景（画面の左から幅 PanelWidth。右の端が境目）。メインメニューと同じ見た目で、帯はカーソルのキャラクターの
            // 位置で左右へ動く（色は入ってきたモードの色。画面が決める。2026-11-14 のユーザーの要望）。
            MainMenuPanel backdrop = MenuUiBuilder.CreateWhitePanel(panel, "Backdrop", new Vector2(0f, 0f), new Vector2(0f, 1f), 0.5f, 0.43f,
                MenuUiBuilder.Accent);
            backdrop.rectTransform.offsetMin = Vector2.zero;
            backdrop.rectTransform.offsetMax = new Vector2(PanelWidth, 0f);
            MenuUiBuilder.CreateHintStrip(panel, HintStripHeight);
            MenuUiBuilder.StyleTitle(MenuUiBuilder.CreateText(panel, "Title", "CHARACTER SELECT", 50, FontStyle.BoldAndItalic, TextAnchor.MiddleLeft,
                new Vector2(0f, 1f), new Vector2(TitleLeft, -30f), new Vector2(720f, 70f), MenuUiBuilder.Ink, false), MenuUiBuilder.Accent);
            // 設定の行（ローカル対戦の時間の制限・モード・CPU の数）は、白い背景の幅に収まるように、長いときは縮める。
            Text timeLimit = AccentTint.MarkOnWhite(MenuUiBuilder.CreateText(panel, "TimeLimit", string.Empty, 24, FontStyle.BoldAndItalic, TextAnchor.MiddleLeft,
                new Vector2(0f, 1f), new Vector2(PlateLeft, -104f), new Vector2(PanelWidth - PlateLeft - 40f, 40f), MenuUiBuilder.Accent));
            FitInWidth(timeLimit, 24);
            // 知らせ（ローカル対戦のチーム対戦で、チームが 1 つしかないときの注意だけ。設定の行の下。だれが選んでいるかと操作の説明は
            // 下の札と下の帯にあるので、右には出さない。2026-11-16 のユーザーの要望）。
            Text message = MenuUiBuilder.CreateText(panel, "Message", string.Empty, 22, FontStyle.Bold, TextAnchor.MiddleLeft,
                new Vector2(0f, 1f), new Vector2(PlateLeft, -140f), new Vector2(PanelWidth - PlateLeft - 40f, 32f), WarningOnWhite, false);
            FitInWidth(message, 22);

            var colors = new Color[CharacterSelectScreen.MaxPlayers];
            for (int i = 0; i < colors.Length; i++)
            {
                colors[i] = SandboxOnlineSceneBuilder.PlayerColors[i].Color;
            }

            // 名前の札のまっすぐな縦の一覧（左の真ん中を基準に。最後は RANDOM。札の左の縁は見出しの 1 文字目の線）。
            int count = roster.Count + 1;
            var grid = new GameObject("Grid", typeof(RectTransform));
            grid.transform.SetParent(panel, false);
            var gridRect = (RectTransform)grid.transform;
            gridRect.anchorMin = gridRect.anchorMax = gridRect.pivot = new Vector2(0f, 0.5f);
            gridRect.anchoredPosition = Vector2.zero;
            gridRect.sizeDelta = new Vector2(PanelWidth + 300f, 1080f);
            // 画面の切り替えで、札を 1 つずつめくって並べる（D-87 の T9）。
            grid.AddComponent<TransitionGroup>();
            var icons = new Object[count];
            for (int i = 0; i < count; i++)
            {
                CharacterConfigAsset character = i < roster.Count ? roster.Get(i) : null;
                float y = FirstPlateY - i * PlateStep;
                icons[i] = CreateIcon(gridRect, i, character, new Vector2(PlateLeft + PlateWidth * 0.5f, y));
            }
            var cursors = new Object[CharacterSelectScreen.MaxPlayers];
            var cursorTags = new Object[CharacterSelectScreen.MaxPlayers];
            for (int p = 0; p < CharacterSelectScreen.MaxPlayers; p++)
            {
                CreateCursor(gridRect, p, colors[p], out RectTransform cursor, out Text tag);
                cursors[p] = cursor;
                cursorTags[p] = tag;
            }

            ShowcaseParts showcase = CreateShowcase(panel);

            // プレイヤーの札（右下に横に並べる。置き場所と大きさは画面が人数から決める CharacterSelectScreen.PlateHome）。
            var corners = new Object[CharacterSelectScreen.MaxPlayers];
            var plates = new Object[CharacterSelectScreen.MaxPlayers];
            var devices = new Object[CharacterSelectScreen.MaxPlayers];
            var logos = new Object[CharacterSelectScreen.MaxPlayers];
            var names = new Object[CharacterSelectScreen.MaxPlayers];
            var tags = new Object[CharacterSelectScreen.MaxPlayers];
            var states = new Object[CharacterSelectScreen.MaxPlayers];
            for (int p = 0; p < CharacterSelectScreen.MaxPlayers; p++)
            {
                GameObject corner = CreateCorner(panel, p, new Vector2(1f, 0f), Vector2.zero, colors[p], out SlantedPlate plate, out Text device,
                    out RawImage logo, out Text name, out Text tag, out Text state);
                var rect = (RectTransform)corner.transform;
                rect.pivot = Vector2.zero;
                rect.anchoredPosition = CharacterSelectScreen.PlateHome(p, false, CornerSize);
                rect.localScale = Vector3.one * CharacterSelectScreen.PlateScale;
                corners[p] = corner;
                plates[p] = plate;
                devices[p] = device;
                logos[p] = logo;
                names[p] = name;
                tags[p] = tag;
                states[p] = state;
            }
            // 操作の説明は 2 行まで（ローカル対戦の MODE・CPU・チームの操作。T9-6）。
            Text hint = MenuUiBuilder.CreateText(panel, "Hint", string.Empty, 19, FontStyle.Bold, TextAnchor.LowerCenter,
                new Vector2(0.5f, 0f), new Vector2(0f, 10f), new Vector2(1500f, 56f), Color.white);

            CharacterDetailsParts details = CreateDetails(panel);

            var screen = panel.gameObject.AddComponent<CharacterSelectScreen>();
            SandboxWireSceneBuilder.SetReference(screen, "_roster", roster);
            SandboxWireSceneBuilder.SetReferenceArray(screen, "_icons", icons);
            SandboxWireSceneBuilder.SetInt(screen, "_columns", 1);
            SandboxWireSceneBuilder.SetReferenceArray(screen, "_cursors", cursors);
            SandboxWireSceneBuilder.SetReferenceArray(screen, "_cursorTags", cursorTags);
            SandboxWireSceneBuilder.SetReferenceArray(screen, "_corners", corners);
            SandboxWireSceneBuilder.SetReferenceArray(screen, "_cornerPlates", plates);
            SandboxWireSceneBuilder.SetReferenceArray(screen, "_cornerDevices", devices);
            SandboxWireSceneBuilder.SetReferenceArray(screen, "_cornerLogos", logos);
            SandboxWireSceneBuilder.SetReferenceArray(screen, "_cornerNames", names);
            SandboxWireSceneBuilder.SetReferenceArray(screen, "_cornerTags", tags);
            SandboxWireSceneBuilder.SetReferenceArray(screen, "_cornerStates", states);
            SandboxWireSceneBuilder.SetReference(screen, "_details", details.Root);
            SandboxWireSceneBuilder.SetReference(screen, "_detailLogo", details.Logo);
            SandboxWireSceneBuilder.SetReference(screen, "_detailName", details.Name);
            SandboxWireSceneBuilder.SetReference(screen, "_detailTags", details.Tags);
            SandboxWireSceneBuilder.SetReferenceArray(screen, "_skillNames", details.SkillNames);
            SandboxWireSceneBuilder.SetReferenceArray(screen, "_skillDescriptions", details.Descriptions);
            SandboxWireSceneBuilder.SetReferenceArray(screen, "_skillCooldowns", details.Cooldowns);
            SandboxWireSceneBuilder.SetReference(screen, "_hint", hint);
            SandboxWireSceneBuilder.SetReference(screen, "_timeLimit", timeLimit);
            SandboxWireSceneBuilder.SetReference(screen, "_message", message);
            SandboxWireSceneBuilder.SetReference(screen, "_backdrop", backdrop);
            SandboxWireSceneBuilder.SetReference(screen, "_showcase", showcase.Root);
            SandboxWireSceneBuilder.SetReference(screen, "_showDiamond", showcase.Diamond);
            SandboxWireSceneBuilder.SetReference(screen, "_showLogo", showcase.Logo);
            SandboxWireSceneBuilder.SetReference(screen, "_showQuestion", showcase.Question);
            SandboxWireSceneBuilder.SetReference(screen, "_showName", showcase.Name);
            SandboxWireSceneBuilder.SetReference(screen, "_showTags", showcase.Tags);
            SandboxWireSceneBuilder.SetReference(screen, "_showTagsPlate", showcase.TagsPlate);
            SandboxWireSceneBuilder.SetReferenceArray(screen, "_showSkillKeys", showcase.SkillKeys);
            SandboxWireSceneBuilder.SetReferenceArray(screen, "_showSkillNames", showcase.SkillNames);
            SandboxWireSceneBuilder.SetReferenceArray(screen, "_showSkillRows", showcase.SkillRows);
            SandboxWireSceneBuilder.SetReference(screen, "_showSkillGroup", showcase.SkillGroup);
            SandboxWireSceneBuilder.SetReference(screen, "_showPalette", showcase.Palette);
            // 技の見本（docs/23 T10-13）。部品がなければ（見本の部屋を作らないシーン）画面の枠も出さない。
            SandboxWireSceneBuilder.SetReference(screen, "_previewFrame", details.PreviewFrame);
            SandboxWireSceneBuilder.SetReference(screen, "_previewImage", details.PreviewImage);
            SandboxWireSceneBuilder.SetReference(screen, "_previewCaption", details.PreviewCaption);
            SandboxWireSceneBuilder.SetReference(screen, "_previewBar", details.PreviewBar);
            SandboxWireSceneBuilder.SetReferenceArray(screen, "_previewKeys", details.PreviewKeys);
            SandboxWireSceneBuilder.SetReferenceArray(screen, "_skillColumns", details.Columns);
            if (preview != null)
            {
                SandboxWireSceneBuilder.SetReference(screen, "_preview", preview);
                // 大きな 3D モデルの舞台（技の見本と同じく、メニューのシーンだけ）。
                SandboxWireSceneBuilder.SetReference(screen, "_stage", SelectModelStageBuilder.Create(showcase.Model));
            }
            for (int i = 0; i < details.Columns.Length; i++)
            {
                ((SlantedPlate)details.Columns[i]).gameObject.AddComponent<SkillPreviewColumn>().Configure(screen, i);
            }
            SandboxOnlineSceneBuilder.SetColors(screen, "_colors", colors);
            // 選んだとき・決めたときの演出（D-89。ユーザーの決定、2026-11-07）。
            panel.gameObject.AddComponent<CharacterSelectMotion>();
            panel.gameObject.SetActive(false);
            return screen;
        }

        // 名前の札 1 つ（メインメニューと同じ斜めの札に、左にロゴ、右に名前）。中心を center に置く（一覧の左下が原点）。character が null なら
        // RANDOM（ロゴの所に「?」）。札はメインメニューの札と同じ演出（画面が選ぶ MenuOption。縁・裏の札・「›››」はキャラクターの色）。
        private static CharacterIcon CreateIcon(RectTransform grid, int index, CharacterConfigAsset character, Vector2 center)
        {
            var go = new GameObject($"Icon{index + 1}", typeof(RectTransform));
            go.transform.SetParent(grid, false);
            var rect = (RectTransform)go.transform;
            rect.anchorMin = rect.anchorMax = Vector2.zero;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = center;
            rect.sizeDelta = new Vector2(PlateWidth, PlateHeight);
            var plate = go.AddComponent<SlantedPlate>();
            plate.Configure(0.35f, 3f, new Color(0.03f, 0.05f, 0.09f, 1f), new Color(1f, 1f, 1f, 0.35f));
            plate.ConfigureBack(1f, new Vector2(-12f, -10f) * (PlateHeight / 96f));
            // 左の絵: 3D モデルのあるキャラクターは顔（札の縁の内側に収めた、札と同じ傾きの形。動かさない。2026-12-25 のユーザーの要望）、
            // ほかはロゴ。どちらも同じ幅の所に置いて、名前の左の端をそろえる。
            const float border = 3f;
            float artLeft = SlantedPlate.InsetSide(0.35f, border);
            if (character != null && character.Face != null)
            {
                CreateFace(go.transform, character, new Vector2(artLeft, 0f), new Vector2(ArtWidth, PlateHeight - border * 2f));
            }
            else
            {
                var logoGo = new GameObject("Logo", typeof(RectTransform));
                logoGo.transform.SetParent(go.transform, false);
                var logoRect = (RectTransform)logoGo.transform;
                logoRect.anchorMin = logoRect.anchorMax = logoRect.pivot = new Vector2(0f, 0.5f);
                float logoSize = PlateHeight - 12f;
                logoRect.anchoredPosition = new Vector2(artLeft + (ArtWidth - logoSize) * 0.5f, 0f);
                logoRect.sizeDelta = new Vector2(logoSize, logoSize);
                if (character != null)
                {
                    var logo = logoGo.AddComponent<RawImage>();
                    logo.texture = character.Logo;
                    logo.raycastTarget = false;
                }
                else
                {
                    AccentTint.Mark(MenuUiBuilder.CreateText(logoGo.transform, "Question", "?", 52, FontStyle.Bold, TextAnchor.MiddleCenter,
                        new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(logoSize, logoSize), MenuUiBuilder.Accent));
                }
            }
            float nameLeft = artLeft + ArtWidth + 8f;
            Text label = BestFit(MenuUiBuilder.CreateText(go.transform, "Name", character != null ? character.DisplayName : "RANDOM", 30, FontStyle.BoldAndItalic,
                TextAnchor.MiddleLeft, new Vector2(0f, 0.5f), new Vector2(nameLeft, 0f), new Vector2(PlateWidth - nameLeft - 24f, 44f), Color.white), 16);
            var button = go.AddComponent<Button>();
            button.transition = Selectable.Transition.None;
            button.targetGraphic = plate;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            var option = go.AddComponent<MenuOption>();
            Color theme = character != null ? character.ThemeColor : MenuUiBuilder.Accent;
            option.Configure(plate, label, null, theme);
            option.SetExternal(true);
            option.SetAccent(theme, true);
            if (character != null)
            {
                // 選んだ札にはキャラクターの色が流れ込む（C2）。縁は中より濃い色にして、境目を見せる（2026-11-16 のユーザーの要望）。
                option.SetSelectedBorder(TitleStroke.Deep(theme));
            }
            MenuUiBuilder.ApplyMainMenuEffects(option, RecedeOnWhite);
            // 選んだ札にはキャラクターの色が流れ込む（D-89 の C2）ので、「›››」は白にする。
            option.SetWhiteChevrons(true);
            var icon = go.AddComponent<CharacterIcon>();
            icon.Configure(index);
            return icon;
        }

        // 顔の絵: 地はキャラクターの色のグラデーション。
        private static void CreateFace(Transform plate, CharacterConfigAsset character, Vector2 left, Vector2 size)
        {
            RectTransform Box(Transform parent, string name)
            {
                var go = new GameObject(name, typeof(RectTransform));
                go.transform.SetParent(parent, false);
                return (RectTransform)go.transform;
            }
            RectTransform root = Box(plate, "Face");
            root.anchorMin = root.anchorMax = root.pivot = new Vector2(0f, 0.5f);
            root.anchoredPosition = left;
            root.sizeDelta = size;
            RectTransform ground = Box(root, "Ground");
            // 顔より広く敷き、名前の下で札の色に溶かす（右の端に境目を出さない。2026-12-25 のユーザーの要望）。
            ground.anchorMin = Vector2.zero;
            ground.anchorMax = new Vector2(0f, 1f);
            ground.pivot = new Vector2(0f, 0.5f);
            ground.offsetMin = Vector2.zero;
            ground.offsetMax = new Vector2(size.x * FaceGroundWidth, 0f);
            var fill = ground.gameObject.AddComponent<SlantedFill>();
            fill.Configure(0.35f, false);
            fill.SetMelt(true);
            Color theme = character.ThemeColor;
            Color deep = TitleStroke.Deep(theme);
            fill.Set(0f, 1f, new Color(deep.r * 0.8f, deep.g * 0.8f, deep.b * 0.8f, 1f), new Color(theme.r, theme.g, theme.b, 1f));
            RectTransform picture = Box(root, "Picture");
            Stretch(picture);
            picture.gameObject.AddComponent<SlantedPicture>().Configure(character.Face, 0.35f, 0.16f);
        }

        // 顔の後ろの色が溶けきるまでの幅（顔の幅の何倍か）。
        private const float FaceGroundWidth = 2.1f;

        private static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }

        // カーソル（プレイヤーの印）: 選んでいる名前の札の左に置く、プレイヤーの色の小さな斜めの札と「1P」などの番号。位置と大きさは画面が
        // 決める（同じ札を選んでいる人の数で縮めて並べる。2026-11-16 のユーザーの要望。それまでは札を囲む枠）。
        private static void CreateCursor(RectTransform grid, int player, Color color, out RectTransform cursor, out Text tag)
        {
            var go = new GameObject($"Cursor{player + 1}P", typeof(RectTransform));
            go.transform.SetParent(grid, false);
            cursor = (RectTransform)go.transform;
            cursor.sizeDelta = new Vector2(CharacterSelectScreen.BadgeWidth, CharacterSelectScreen.BadgeHeight);
            var badge = go.AddComponent<SlantedPlate>();
            badge.Configure(0.35f, 2f, color, new Color(0f, 0f, 0f, 0.35f));
            badge.raycastTarget = false;
            tag = MenuUiBuilder.CreateText(go.transform, "Tag", $"{player + 1}P", 21, FontStyle.BoldAndItalic, TextAnchor.MiddleCenter,
                new Vector2(0.5f, 0.5f), Vector2.zero, cursor.sizeDelta, Color.white);
            go.SetActive(false);
        }

        private sealed class ShowcaseParts
        {
            public RectTransform Root;
            public Graphic Diamond;
            public RawImage Logo;
            public Text Question;
            public Text Name;
            public Text Tags;
            public SlantedPlate TagsPlate;
            public Object[] SkillKeys;
            public Object[] SkillNames;
            public Object[] SkillRows;
            public CanvasGroup SkillGroup;
            public PaletteSwatch Palette;
            public RawImage Model;
        }

        // 右の大きな表示（右の真ん中を基準に。原点はその左下）: 右の縦の線（RightAxis）に右寄せで、上から名前（白にキャラクターの色の縁取り）と
        // ハッシュタグ、キャラクターの色の菱形の上のロゴ（RANDOM は「?」。菱形の右の角が縦の線）、Q・E・R の技の名前の札（だれが選んでいるかと
        // 操作の説明は下の札と下の帯にあるので出さない。2026-11-16）。
        private static ShowcaseParts CreateShowcase(RectTransform panel)
        {
            var holder = new GameObject("ShowcaseArea", typeof(RectTransform));
            holder.transform.SetParent(panel, false);
            var area = (RectTransform)holder.transform;
            area.anchorMin = area.anchorMax = area.pivot = new Vector2(1f, 0.5f);
            area.anchoredPosition = Vector2.zero;
            area.sizeDelta = ShowcaseSize;
            var go = new GameObject("Showcase", typeof(RectTransform));
            go.transform.SetParent(area, false);
            var root = (RectTransform)go.transform;
            root.anchorMin = Vector2.zero;
            root.anchorMax = Vector2.one;
            root.offsetMin = root.offsetMax = Vector2.zero;
            var parts = new ShowcaseParts { Root = root };

            // 大きな 3D モデル（SelectModelStage が写した透明な絵）。ロゴと技の札の左に、いちばん後ろへ置く（足もとは色違いの見本の後ろに重なってよい。
            // 2026-12-25 のユーザーの要望）。
            var modelGo = new GameObject("Model", typeof(RectTransform));
            modelGo.transform.SetParent(root, false);
            var modelRect = (RectTransform)modelGo.transform;
            modelRect.anchorMin = modelRect.anchorMax = modelRect.pivot = new Vector2(0f, 0f);
            modelRect.anchoredPosition = new Vector2(ModelCenterX - ModelSize.x * 0.5f, 0f);
            modelRect.sizeDelta = ModelSize;
            parts.Model = modelGo.AddComponent<RawImage>();
            parts.Model.raycastTarget = false;
            parts.Model.enabled = false;

            // 名前（右寄せ。白にキャラクターの色の縁取り。名前が変わると 1 文字ずつはねる）とハッシュタグ。
            Text name = MenuUiBuilder.CreateText(root, "Name", string.Empty, 80, FontStyle.BoldAndItalic, TextAnchor.MiddleRight,
                Vector2.zero, new Vector2(RightAxis, 975f), new Vector2(900f, 104f), Color.white, false);
            name.rectTransform.pivot = new Vector2(1f, 0.5f);
            BestFit(name, 40);
            var stroke = name.gameObject.AddComponent<TitleStroke>();
            stroke.Configure(8f, 10f, MenuUiBuilder.Accent);
            name.gameObject.AddComponent<LetterRise>();
            parts.Name = name;
            // ハッシュタグは入ってきたモードのイメージカラー（下の札のハッシュタグと同じ。2026-11-16 のユーザーの要望）。後ろの帯や空の色に
            // 溶けないように、技の札と同じ暗い札に載せる（幅は文字に合わせる）。
            var tagsPlate = new GameObject("TagsPlate", typeof(RectTransform));
            tagsPlate.transform.SetParent(root, false);
            var tagsRect = (RectTransform)tagsPlate.transform;
            tagsRect.anchorMin = tagsRect.anchorMax = Vector2.zero;
            tagsRect.pivot = new Vector2(1f, 0.5f);
            tagsRect.anchoredPosition = new Vector2(RightAxis, 899f);
            tagsRect.sizeDelta = new Vector2(400f, 40f);
            parts.TagsPlate = tagsPlate.AddComponent<SlantedPlate>();
            parts.TagsPlate.Configure(0.35f, 0f, new Color(0.03f, 0.05f, 0.09f, 1f), Color.clear);
            parts.TagsPlate.raycastTarget = false;
            parts.Tags = AccentTint.Mark(MenuUiBuilder.CreateText(root, "Tags", string.Empty, 28, FontStyle.Bold, TextAnchor.MiddleRight,
                Vector2.zero, new Vector2(RightAxis - CharacterSelectScreen.TagsPadding, 899f), new Vector2(900f, 40f), MenuUiBuilder.Accent, false));
            parts.Tags.rectTransform.pivot = new Vector2(1f, 0.5f);

            // ロゴの菱形（キャラクターの色）と、その内側の淡い菱形。
            float side = DiamondHalf * Mathf.Sqrt(2f);
            parts.Diamond = Diamond(root, "Diamond", side, new Color(1f, 1f, 1f, 0.92f));
            Diamond(root, "DiamondInner", side * 0.9f, new Color(1f, 1f, 1f, 0.32f));
            var logoGo = new GameObject("Logo", typeof(RectTransform));
            logoGo.transform.SetParent(root, false);
            var logoRect = (RectTransform)logoGo.transform;
            logoRect.anchorMin = logoRect.anchorMax = Vector2.zero;
            logoRect.pivot = new Vector2(0.5f, 0.5f);
            logoRect.anchoredPosition = ArtCenter;
            logoRect.sizeDelta = new Vector2(LogoSize, LogoSize);
            parts.Logo = logoGo.AddComponent<RawImage>();
            parts.Logo.raycastTarget = false;
            parts.Question = MenuUiBuilder.CreateText(root, "Question", "?", 170, FontStyle.Bold, TextAnchor.MiddleCenter,
                Vector2.zero, ArtCenter, new Vector2(LogoSize, LogoSize), Color.white);
            parts.Question.rectTransform.pivot = new Vector2(0.5f, 0.5f);

            // Q・E・R の技の名前の札（縦の線に右寄せ。メインメニューの札と同じ演出。画面が選ぶ MenuOption で、いつも選んだ見た目にし、
            // キャラクターが変わると選んだ瞬間の演出をやり直す）。
            string[] keys = { "Q", "E", "R" };
            int count = CharacterSelectScreen.SkillSlots.Length;
            parts.SkillKeys = new Object[count];
            parts.SkillNames = new Object[count];
            parts.SkillRows = new Object[count];
            var skills = new GameObject("Skills", typeof(RectTransform));
            skills.transform.SetParent(root, false);
            var skillsRect = (RectTransform)skills.transform;
            skillsRect.anchorMin = Vector2.zero;
            skillsRect.anchorMax = Vector2.one;
            skillsRect.offsetMin = skillsRect.offsetMax = Vector2.zero;
            // 技の説明を出している間は薄くする（説明の見本の画面と重なるため。docs/23 T10-13）。
            parts.SkillGroup = skills.AddComponent<CanvasGroup>();
            parts.SkillGroup.blocksRaycasts = false;
            for (int k = 0; k < count; k++)
            {
                var row = new GameObject($"Skill{keys[k]}", typeof(RectTransform));
                row.transform.SetParent(skills.transform, false);
                var rowRect = (RectTransform)row.transform;
                rowRect.anchorMin = rowRect.anchorMax = Vector2.zero;
                rowRect.pivot = new Vector2(1f, 0.5f);
                // 選んだ見た目のときに縦の線にそろうように、置き場所は選んだときに左へ動く分だけ右（選んだ瞬間の演出で左へ動いて止まる）。
                rowRect.anchoredPosition = new Vector2(RightAxis + SkillShift, SkillTopY - k * SkillStep);
                rowRect.sizeDelta = new Vector2(SkillWidth, SkillHeight);
                var plate = row.AddComponent<SlantedPlate>();
                plate.Configure(0.35f, 3f, new Color(0.03f, 0.05f, 0.09f, 1f), new Color(1f, 1f, 1f, 0.35f));
                plate.ConfigureBack(1f, new Vector2(-12f, -10f) * (SkillHeight / 96f));
                plate.raycastTarget = false;
                // キーの四角（キャラクターの色）と文字。
                var keyGo = new GameObject("Key", typeof(RectTransform));
                keyGo.transform.SetParent(row.transform, false);
                var keyRect = (RectTransform)keyGo.transform;
                keyRect.anchorMin = keyRect.anchorMax = keyRect.pivot = new Vector2(0f, 0.5f);
                keyRect.anchoredPosition = new Vector2(SkillHeight * 0.35f * 0.5f + 12f, 0f);
                keyRect.sizeDelta = new Vector2(40f, 40f);
                var keyBox = keyGo.AddComponent<SlantedPlate>();
                keyBox.Configure(0.35f, 0f, Color.white, Color.clear);
                keyBox.raycastTarget = false;
                MenuUiBuilder.CreateText(keyGo.transform, "Letter", keys[k], 26, FontStyle.BoldAndItalic, TextAnchor.MiddleCenter,
                    new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(40f, 40f), MenuUiBuilder.Ink, false);
                float labelLeft = keyRect.anchoredPosition.x + 40f + 22f;
                Text skill = BestFit(MenuUiBuilder.CreateText(row.transform, "Name", string.Empty, 26, FontStyle.Bold, TextAnchor.MiddleLeft,
                    new Vector2(0f, 0.5f), new Vector2(labelLeft, 0f), new Vector2(SkillWidth - labelLeft - 30f, 44f), Color.white), 16);
                var button = row.AddComponent<Button>();
                button.transition = Selectable.Transition.None;
                button.targetGraphic = plate;
                button.navigation = new Navigation { mode = Navigation.Mode.None };
                button.interactable = true;
                var option = row.AddComponent<MenuOption>();
                option.Configure(plate, skill, null, MenuUiBuilder.Accent);
                option.SetExternal(true);
                option.SetAccent(MenuUiBuilder.Accent, true);
                option.SetSelectedShift(new Vector2(-SkillShift, 0f));
                MenuUiBuilder.ApplyMainMenuEffects(option, 1f);
                // 技の札だけ、縁が光る演出（導火線・明滅）を出さない（2026-11-16 のユーザーの要望）。
                option.SetEdgeLight(false);
                parts.SkillKeys[k] = keyBox;
                parts.SkillNames[k] = skill;
                parts.SkillRows[k] = option;
            }
            // 衣装の色違いの見本（V-14。技の札の左、E と R の行の横。名前は札の下に右寄せ。技の説明を出している間は技の札と一緒に薄くする）。
            // 技の札の下に置くと、画面の高さが低い（16:10 より横長でない窓など）ときに右下のプレイヤーの札と重なるので、横に置く。
            float swatchRight = RightAxis - SkillWidth + SkillShift - 30f;
            float swatchWidth = MissionShopUiBuilder.ChipsWidth;
            float swatchTop = SkillTopY - SkillStep * 1.5f + (56f + 34f) * 0.5f;
            parts.Palette = MissionShopUiBuilder.CreatePaletteSwatch(skills.transform, "Palette", Vector2.zero,
                new Vector2(swatchRight - swatchWidth, swatchTop), 22, true);
            return parts;
        }

        // 45° 回した四角（菱形）。中心はロゴと同じ。
        private static Graphic Diamond(RectTransform parent, string name, float size, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rect = (RectTransform)go.transform;
            rect.anchorMin = rect.anchorMax = Vector2.zero;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = ArtCenter;
            rect.sizeDelta = new Vector2(size, size);
            rect.localRotation = Quaternion.Euler(0f, 0f, 45f);
            var image = go.AddComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        // 四隅の枠 1 つ（番号、機器か名前、ロゴ、名前、ハッシュタグ、状態）。
        private static GameObject CreateCorner(RectTransform panel, int player, Vector2 anchor, Vector2 position, Color color,
            out SlantedPlate plate, out Text device, out RawImage logo, out Text name, out Text tags, out Text state)
        {
            var go = new GameObject($"Corner{player + 1}P", typeof(RectTransform));
            go.transform.SetParent(panel, false);
            var rect = (RectTransform)go.transform;
            rect.anchorMin = rect.anchorMax = rect.pivot = anchor;
            rect.anchoredPosition = position;
            rect.sizeDelta = CornerSize;
            plate = go.AddComponent<SlantedPlate>();
            plate.Configure(0.06f, 3f, new Color(0.03f, 0.05f, 0.09f, 0.45f), new Color(1f, 1f, 1f, 0.2f));
            plate.raycastTarget = false;
            MenuUiBuilder.CreateText(go.transform, "Number", $"{player + 1}P", 46, FontStyle.BoldAndItalic, TextAnchor.UpperLeft,
                new Vector2(0f, 1f), new Vector2(34f, -10f), new Vector2(120f, 56f), color);
            device = MenuUiBuilder.CreateText(go.transform, "Device", string.Empty, 18, FontStyle.Bold, TextAnchor.UpperRight,
                new Vector2(1f, 1f), new Vector2(-26f, -22f), new Vector2(240f, 30f), new Color(1f, 1f, 1f, 0.75f));
            var logoGo = new GameObject("Logo", typeof(RectTransform));
            logoGo.transform.SetParent(go.transform, false);
            var logoRect = (RectTransform)logoGo.transform;
            logoRect.anchorMin = logoRect.anchorMax = logoRect.pivot = new Vector2(0f, 1f);
            logoRect.anchoredPosition = new Vector2(30f, -70f);
            logoRect.sizeDelta = new Vector2(140f, 140f);
            logo = logoGo.AddComponent<RawImage>();
            logo.raycastTarget = false;
            logo.enabled = false;
            name = BestFit(MenuUiBuilder.CreateText(go.transform, "Name", string.Empty, 28, FontStyle.BoldAndItalic, TextAnchor.MiddleLeft,
                new Vector2(0f, 1f), new Vector2(184f, -84f), new Vector2(226f, 44f), Color.white), 16);
            tags = AccentTint.Mark(MenuUiBuilder.CreateText(go.transform, "Tags", string.Empty, 20, FontStyle.Bold, TextAnchor.UpperLeft,
                new Vector2(0f, 1f), new Vector2(184f, -126f), new Vector2(226f, 80f), MenuUiBuilder.Accent));
            tags.horizontalOverflow = HorizontalWrapMode.Wrap;
            state = MenuUiBuilder.CreateText(go.transform, "State", string.Empty, 26, FontStyle.BoldAndItalic, TextAnchor.MiddleLeft,
                new Vector2(0f, 0f), new Vector2(34f, 18f), new Vector2(380f, 40f), Color.white);
            return go;
        }

        private sealed class CharacterDetailsParts
        {
            public RectTransform Root;
            public RawImage Logo;
            public Text Name;
            public Text Tags;
            public Object[] SkillNames;
            public Object[] Descriptions;
            public Object[] Cooldowns;
            public Object[] Columns;
            public RectTransform PreviewFrame;
            public RawImage PreviewImage;
            public Text PreviewCaption;
            public RectTransform PreviewBar;
            public Object[] PreviewKeys;
        }

        // 技の見本の画面（16:9）の大きさと置き場所（技の説明の右下から。下の端は Q・E・R の列の上。上は説明の上の端から少し出る）。
        private static readonly Vector2 PreviewSize = new Vector2(544f, 306f);
        private const float PreviewRight = 40f;
        private const float PreviewBottom = 268f;

        // 下からせり出す技の説明（高さ 450。画面の下に置き、ふだんは隠す）。左にロゴ、その右に名前とハッシュタグ、その下に Q・E・R の 3 列。
        private static CharacterDetailsParts CreateDetails(RectTransform panel)
        {
            RectTransform info = MenuUiBuilder.CreateFull(panel, "Details");
            info.anchorMin = new Vector2(0f, 0f);
            info.anchorMax = new Vector2(1f, 0f);
            info.pivot = new Vector2(0.5f, 0f);
            info.offsetMin = new Vector2(0f, 0f);
            info.offsetMax = new Vector2(0f, 450f);
            MenuUiBuilder.CreateFill(info, "Band", new Color(0.01f, 0.02f, 0.04f, 0.92f), Vector2.zero, Vector2.one);
            AccentTint.Mark(MenuUiBuilder.CreateFill(info, "Edge", MenuUiBuilder.Accent, new Vector2(0f, 1f), new Vector2(1f, 1f))).rectTransform.offsetMin =
                new Vector2(0f, -3f);

            var logoGo = new GameObject("Logo", typeof(RectTransform));
            logoGo.transform.SetParent(info, false);
            var logoRect = (RectTransform)logoGo.transform;
            logoRect.anchorMin = logoRect.anchorMax = logoRect.pivot = new Vector2(0f, 1f);
            logoRect.anchoredPosition = new Vector2(90f, -22f);
            logoRect.sizeDelta = new Vector2(150f, 150f);
            var logo = logoGo.AddComponent<RawImage>();
            logo.raycastTarget = false;

            // 名前とハッシュタグ（横に並べる。ハッシュタグは名前の長さに合わせて名前のすぐ右）。
            var header = new GameObject("Header", typeof(RectTransform));
            header.transform.SetParent(info, false);
            var headerRect = (RectTransform)header.transform;
            headerRect.anchorMin = headerRect.anchorMax = headerRect.pivot = new Vector2(0f, 1f);
            headerRect.anchoredPosition = new Vector2(270f, -58f);
            headerRect.sizeDelta = new Vector2(1500f, 90f);
            var row = header.AddComponent<HorizontalLayoutGroup>();
            row.childAlignment = TextAnchor.LowerLeft;
            row.spacing = 36f;
            row.childControlWidth = true;
            row.childControlHeight = false;
            row.childForceExpandWidth = false;
            row.childForceExpandHeight = false;
            Text name = MenuUiBuilder.CreateText(header.transform, "Name", string.Empty, 60, FontStyle.BoldAndItalic,
                TextAnchor.LowerLeft, new Vector2(0f, 0f), Vector2.zero, new Vector2(500f, 84f), Color.white);
            Text tags = AccentTint.Mark(MenuUiBuilder.CreateText(header.transform, "Tags", string.Empty, 30, FontStyle.Bold,
                TextAnchor.LowerLeft, new Vector2(0f, 0f), Vector2.zero, new Vector2(500f, 52f), MenuUiBuilder.Accent));
            // 閉じ方は、右上の見本の画面の左に出す（docs/23 T10-13）。
            MenuUiBuilder.Prompt(MenuUiBuilder.Localize(MenuUiBuilder.CreateText(info, "Close", "F1 / SELECT: CLOSE", 18, FontStyle.Bold, TextAnchor.UpperRight,
                new Vector2(1f, 1f), new Vector2(-PreviewRight - PreviewSize.x - 28f, -16f), new Vector2(400f, 28f), new Color(1f, 1f, 1f, 0.6f)),
                "F1 ／ SELECT: 閉じる"));

            var skills = new GameObject("Skills", typeof(RectTransform));
            skills.transform.SetParent(info, false);
            var skillsRect = (RectTransform)skills.transform;
            skillsRect.anchorMin = new Vector2(0f, 1f);
            skillsRect.anchorMax = new Vector2(1f, 1f);
            skillsRect.pivot = new Vector2(0.5f, 1f);
            skillsRect.offsetMin = new Vector2(90f, -190f - 236f);
            skillsRect.offsetMax = new Vector2(-90f, -190f);
            string[] keys = { "Q", "E", "R" };
            int count = CharacterSelectScreen.SkillSlots.Length;
            var parts = new CharacterDetailsParts
            {
                Root = info, Logo = logo, Name = name, Tags = tags,
                SkillNames = new Object[count], Descriptions = new Object[count], Cooldowns = new Object[count], Columns = new Object[count],
            };
            CreatePreviewMonitor(info, parts, keys);
            for (int i = 0; i < count; i++)
            {
                RectTransform column = MenuUiBuilder.CreateFull(skills.transform, $"Skill{keys[i]}");
                column.anchorMin = new Vector2((float)i / count, 0f);
                column.anchorMax = new Vector2((float)(i + 1) / count, 1f);
                column.offsetMin = Vector2.zero;
                column.offsetMax = new Vector2(-30f, 0f);
                var plate = column.gameObject.AddComponent<SlantedPlate>();
                plate.Configure(0.06f, 2f, new Color(0.03f, 0.05f, 0.09f, 0.7f), CharacterSelectScreen.ColumnBorderIdle);
                // クリックすると、この技から見本を見せ直す（SkillPreviewColumn。docs/23 T10-13）。
                plate.raycastTarget = true;
                parts.Columns[i] = plate;
                AccentTint.Mark(MenuUiBuilder.CreateText(column, "Key", keys[i], 36, FontStyle.BoldAndItalic, TextAnchor.MiddleLeft,
                    new Vector2(0f, 1f), new Vector2(26f, -12f), new Vector2(50f, 48f), MenuUiBuilder.Accent));
                Text skillName = MenuUiBuilder.CreateText(column, "Name", string.Empty, 32, FontStyle.Bold, TextAnchor.MiddleLeft,
                    new Vector2(0f, 1f), Vector2.zero, Vector2.zero, Color.white);
                StretchTop(skillName, 80f, 20f, 12f, 48f);
                // 説明は 4 行まで（細い字。クールタイムの行は列の下に固定する）。文なので、英語でも読みやすい日本語の字体（M PLUS 1。
                // 英字も入っている）で書き、行の間を少し詰める（字体の行の高さが大きいので。D-77）。
                Text description = MenuUiBuilder.CreateText(column, "Description", string.Empty, 21, FontStyle.Normal,
                    TextAnchor.UpperLeft, new Vector2(0f, 1f), Vector2.zero, Vector2.zero, new Color(1f, 1f, 1f, 0.92f));
                StretchTop(description, 26f, 30f, 68f, 120f);
                description.horizontalOverflow = HorizontalWrapMode.Wrap;
                description.font = GameFonts.Japanese;
                description.lineSpacing = 0.95f;
                // 句読点を行の頭に置かずに折り返す（枠の幅が変わったら入れ直す）。
                description.gameObject.AddComponent<LineBreakText>();
                Text cooldown = MenuUiBuilder.CreateText(column, "Cooldown", string.Empty, 22, FontStyle.Bold, TextAnchor.MiddleLeft,
                    new Vector2(0f, 1f), Vector2.zero, Vector2.zero, new Color(1f, 0.85f, 0.3f));
                StretchTop(cooldown, 26f, 20f, 196f, 34f);
                parts.SkillNames[i] = skillName;
                parts.Descriptions[i] = description;
                parts.Cooldowns[i] = cooldown;
            }
            info.gameObject.SetActive(false);
            return parts;
        }

        // 技の見本の画面（docs/23 T10-13）: 暗い枠に見本の絵、上の帯に見せている技のキーと名前と Q・E・R の印、下の辺に進み具合の線。
        private static void CreatePreviewMonitor(RectTransform info, CharacterDetailsParts parts, string[] keys)
        {
            var go = new GameObject("Preview", typeof(RectTransform));
            go.transform.SetParent(info, false);
            var frame = (RectTransform)go.transform;
            frame.anchorMin = frame.anchorMax = frame.pivot = new Vector2(1f, 0f);
            frame.anchoredPosition = new Vector2(-PreviewRight, PreviewBottom);
            frame.sizeDelta = PreviewSize;
            Image border = MenuUiBuilder.CreateFill(frame, "Border", new Color(1f, 1f, 1f, 0.3f), Vector2.zero, Vector2.one);
            border.rectTransform.offsetMin = new Vector2(-3f, -3f);
            border.rectTransform.offsetMax = new Vector2(3f, 3f);
            MenuUiBuilder.CreateFill(frame, "Back", new Color(0.035f, 0.045f, 0.07f, 1f), Vector2.zero, Vector2.one);
            RectTransform imageRect = MenuUiBuilder.CreateFull(frame, "Image");
            var image = imageRect.gameObject.AddComponent<RawImage>();
            image.raycastTarget = false;
            // 上の辺の線（画面のイメージカラー。説明の上の線と同じ）。
            Image edge = AccentTint.Mark(MenuUiBuilder.CreateFill(frame, "Edge", MenuUiBuilder.Accent, new Vector2(0f, 1f), new Vector2(1f, 1f)));
            edge.rectTransform.offsetMin = new Vector2(-3f, 0f);
            edge.rectTransform.offsetMax = new Vector2(3f, 4f);

            Image band = MenuUiBuilder.CreateFill(frame, "CaptionBand", new Color(0f, 0f, 0f, 0.55f), new Vector2(0f, 1f), new Vector2(1f, 1f));
            band.rectTransform.offsetMin = new Vector2(0f, -40f);
            Text caption = MenuUiBuilder.CreateText(frame, "Caption", string.Empty, 22, FontStyle.Bold, TextAnchor.MiddleLeft,
                new Vector2(0f, 1f), new Vector2(16f, -6f), new Vector2(PreviewSize.x - 150f, 30f), Color.white);
            caption.horizontalOverflow = HorizontalWrapMode.Wrap;
            caption.resizeTextForBestFit = true;
            caption.resizeTextMinSize = 14;
            caption.resizeTextMaxSize = 22;
            parts.PreviewKeys = new Object[keys.Length];
            for (int i = 0; i < keys.Length; i++)
            {
                var keyGo = new GameObject($"Key{keys[i]}", typeof(RectTransform));
                keyGo.transform.SetParent(frame, false);
                var keyRect = (RectTransform)keyGo.transform;
                keyRect.anchorMin = keyRect.anchorMax = keyRect.pivot = new Vector2(1f, 1f);
                keyRect.anchoredPosition = new Vector2(-12f - (keys.Length - 1 - i) * 38f, -6f);
                keyRect.sizeDelta = new Vector2(30f, 28f);
                var keyBox = keyGo.AddComponent<SlantedPlate>();
                keyBox.Configure(0.3f, 0f, new Color(1f, 1f, 1f, 0.18f), Color.clear);
                keyBox.raycastTarget = false;
                MenuUiBuilder.CreateText(keyGo.transform, "Letter", keys[i], 18, FontStyle.BoldAndItalic, TextAnchor.MiddleCenter,
                    new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(30f, 28f), MenuUiBuilder.Ink, false);
                parts.PreviewKeys[i] = keyBox;
            }
            Image track = MenuUiBuilder.CreateFill(frame, "Track", new Color(1f, 1f, 1f, 0.15f), Vector2.zero, new Vector2(1f, 0f));
            track.rectTransform.offsetMax = new Vector2(0f, 5f);
            Image bar = AccentTint.Mark(MenuUiBuilder.CreateFill(track.rectTransform, "Bar", MenuUiBuilder.Accent, Vector2.zero, new Vector2(0f, 1f)));
            parts.PreviewFrame = frame;
            parts.PreviewImage = image;
            parts.PreviewCaption = caption;
            parts.PreviewBar = bar.rectTransform;
            frame.gameObject.SetActive(false);
        }

        // 長い名前は枠に収まるまで小さくする（最小 min。1 行で収まる大きさを先に選ぶ）。
        private static Text BestFit(Text text, int min)
        {
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Truncate;
            text.resizeTextForBestFit = true;
            text.resizeTextMinSize = min;
            text.resizeTextMaxSize = text.fontSize;
            return text;
        }

        // 文字を親の横幅いっぱいに広げる（左右の余白 left・right、親の上から top の位置に高さ height）。
        private static void StretchTop(Text text, float left, float right, float top, float height)
        {
            RectTransform rect = text.rectTransform;
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(1f, 1f);
            rect.pivot = new Vector2(0f, 1f);
            rect.offsetMin = new Vector2(left, -top - height);
            rect.offsetMax = new Vector2(-right, -top);
        }
    }
}
