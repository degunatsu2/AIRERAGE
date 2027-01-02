using Airerage.Runtime.Presentation;
using Airerage.Runtime.Simulation;
using Airerage.Runtime.UI;
using Airerage.Runtime.UI.Shapes;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Airerage.Editor
{
    /// <summary>
    /// メニューと一時停止の画面（uGUI。D-65、D-69）を作る部品（docs/15 T6-1）。基準の画面の大きさは 1920×1080。
    /// 文字はゲームの字体（GameFonts。英字は Orbitron、足りない字は M PLUS 1。D-77）。
    /// </summary>
    internal static class MenuUiBuilder
    {
        public static readonly Color Accent = new Color(0.35f, 0.85f, 1f);

        /// <summary>画面いっぱいの Canvas（画面に重ねる。大きさは 1920×1080 を基準に合わせる）。</summary>
        public static Canvas CreateCanvas(string name, int sortingOrder)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = sortingOrder;
            var scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            go.AddComponent<GraphicRaycaster>();
            return canvas;
        }

        /// <summary>親いっぱいに広がる、空の入れ物。</summary>
        public static RectTransform CreateFull(Transform parent, string name)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rect = (RectTransform)go.transform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            return rect;
        }

        /// <summary>
        /// メインメニューの項目のイメージカラー（SINGLE・LOCAL・NETWORK・TRAINING・OPTIONS・QUIT の順。2026-11-07。値は MenuAccents）。
        /// 札の縁・裏の札・縁を回る光・左の絵・右の見出しの札、キャラクター選択へ入る斜めの札、その項目から入った画面の文字に使う。
        /// </summary>
        public static Color[] MainAccents => MenuAccents.MainItems();

        /// <summary>OPTIONS のイメージカラー（オプションの画面の札の縁と裏の札・文字。2026-11-07）。</summary>
        public static Color OptionsAccent => MenuAccents.Options;

        /// <summary>
        /// 見出しの札（HeadingPlate。墨の面に白い文字、後ろにイメージカラーの裏の札。2026-11-08 のユーザーの要望、2026-12-26 に面の色を変えた）。
        /// anchor を基準に、画面の右の端から HeadingBleed だけはみ出させて、縦は y に置く。高さ height、文字の大きさ fontSize（幅が maxWidth を
        /// 超えるなら小さくする）。一覧の画面の、右の見出し。
        /// </summary>
        public static HeadingPlate CreateHeadingPlate(Transform parent, string name, float anchor, float y, float height, int fontSize, float maxWidth, float padding)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var root = (RectTransform)go.transform;
            var pivot = new Vector2(1f, 0.5f);
            root.anchorMin = root.anchorMax = new Vector2(1f, anchor);
            root.pivot = pivot;
            root.anchoredPosition = new Vector2(HeadingBleed, y);
            root.sizeDelta = new Vector2(maxWidth, height);
            var faces = new RectTransform[2];
            var plates = new SlantedPlate[2];
            var texts = new Text[2];
            for (int i = 0; i < 2; i++)
            {
                var face = new GameObject(i == 0 ? "PlateA" : "PlateB", typeof(RectTransform));
                face.transform.SetParent(root, false);
                var rect = (RectTransform)face.transform;
                rect.anchorMin = rect.anchorMax = pivot;
                rect.pivot = pivot;
                rect.anchoredPosition = Vector2.zero;
                rect.sizeDelta = new Vector2(maxWidth, height);
                var plate = face.AddComponent<SlantedPlate>();
                plate.Configure(Skin.Lean, 0f, Skin.Ink, Accent);
                // 裏の札（高さ 96 で左へ 13・下へ 10）を、札の高さに合わせて大きくする。
                plate.ConfigureBack(0.8f, new Vector2(-13f, -10f) * (height / 96f));
                plate.raycastTarget = false;
                face.AddComponent<CanvasGroup>().alpha = 0f;
                // 文字は、画面の端から出ている分を除いた、見えている所の真ん中。
                Text word = CreateText(rect, "Word", string.Empty, fontSize, FontStyle.Italic, TextAnchor.MiddleCenter,
                    new Vector2(0.5f, 0.5f), new Vector2(-HeadingBleed * 0.5f, 0f), new Vector2(maxWidth, height), Color.white, false);
                word.font = GameFonts.LatinBlack;
                faces[i] = rect;
                plates[i] = plate;
                texts[i] = word;
            }
            var heading = go.AddComponent<HeadingPlate>();
            heading.Configure(faces, plates, texts, padding, maxWidth, fontSize, HeadingBleed);
            return heading;
        }

        /// <summary>見出しの札が、画面の右の端からはみ出す幅（ピクセル）。</summary>
        private const float HeadingBleed = 60f;

        /// <summary>
        /// 説明の札（DescriptionPlate。2026-11-08）: 紙に墨の文字の斜めの札。anchor を基準に、札の右上の角を position に置く。幅 width、
        /// 高さは文に合わせる（実行中）。裏の札の色は出すときに決める。文は M PLUS 1 で、句読点を行の頭に置かずに折り返す。
        /// </summary>
        public static DescriptionPlate CreateDescriptionPlate(Transform parent, string name, Vector2 anchor, Vector2 position, float width, int fontSize,
            bool wrapRules = true)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rect = (RectTransform)go.transform;
            rect.anchorMin = rect.anchorMax = anchor;
            rect.pivot = new Vector2(1f, 1f);
            rect.anchoredPosition = position;
            rect.sizeDelta = new Vector2(width, 120f);
            var plate = go.AddComponent<SlantedPlate>();
            plate.Configure(Skin.Lean, 0f, Skin.Paper, Accent);
            plate.ConfigureBack(0.6f, new Vector2(-10f, -9f));
            plate.raycastTarget = false;
            Text text = CreateText(rect, "Description", string.Empty, fontSize, FontStyle.Bold, TextAnchor.UpperLeft,
                new Vector2(0f, 1f), Vector2.zero, Vector2.zero, Ink, false);
            RectTransform textRect = text.rectTransform;
            textRect.anchorMin = Vector2.zero;
            textRect.anchorMax = Vector2.one;
            textRect.pivot = new Vector2(0.5f, 0.5f);
            // 左右の余白は DescriptionPlate が札の高さから決める（札の傾きの分は、行ごとに横へずらして合わせる）。
            textRect.offsetMin = new Vector2(50f, 22f);
            textRect.offsetMax = new Vector2(-46f, -22f);
            text.gameObject.AddComponent<LineLean>();
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            // 説明は文なので、英語でも読みやすい日本語の字体（M PLUS 1。英字も入っている。D-77）。
            text.font = GameFonts.JapaneseBold;
            if (wrapRules)
            {
                // 実行中に文を入れる札は、句読点を行の頭に置かずに折り返す（決まった文を LocalizedText で出す札には付けない）。
                text.gameObject.AddComponent<LineBreakText>();
            }
            var description = go.AddComponent<DescriptionPlate>();
            description.Configure(text, 22f, 84f);
            return description;
        }

        /// <summary>
        /// 白い背景の上の文字の色（D-92 の T1。真っ黒をやめた、青みのある深い墨色。2026-11-09）。項目名・見出しの札・説明の札の文字。
        /// </summary>
        public static readonly Color Ink = new Color(0.165f, 0.173f, 0.263f);

        /// <summary>白い背景の上の説明の文の色（D-92 の T1。灰色に寄せた墨色。待機所・キャラクター選択の案内）。</summary>
        public static readonly Color InkSoft = new Color(0.373f, 0.392f, 0.502f);

        /// <summary>見出しの文字の左の端（画面の左の端から）。一覧の札の左の縁もこの線にそろえる（2026-11-08 のユーザーの要望）。</summary>
        public const float TitleLeft = 122f;

        /// <summary>見出しの文字の真ん中の高さ（画面の上の端から）と、いちばん大きい字の大きさ。</summary>
        private const float TitleMiddle = 76f;
        private const int TitleSize = 58;

        /// <summary>
        /// 画面の左上の見出し（docs/15 6.84）: 文字を白にして、画面の角からはみ出す墨の面（HeadingSlab）に載せる。面の後ろは画面の色で、AccentTint で
        /// 塗る（初めは accent）。場所はどの画面も同じ。
        /// 見出しは画面の根もとの子として作っておくこと。同じ文字を返す。
        /// </summary>
        public static Text StyleTitle(Text title, Color accent)
        {
            Transform screen = title.transform.parent;
            title.color = Color.white;
            title.fontSize = Mathf.Min(title.fontSize, TitleSize);
            title.alignment = TextAnchor.MiddleLeft;
            Outline outline = title.GetComponent<Outline>();
            if (outline != null)
            {
                Object.DestroyImmediate(outline);
            }
            RectTransform rect = title.rectTransform;
            rect.anchorMin = rect.anchorMax = new Vector2(0f, 1f);
            rect.pivot = new Vector2(0f, 0.5f);
            rect.anchoredPosition = new Vector2(TitleLeft - TitleBearing, -TitleMiddle);
            rect.sizeDelta = new Vector2(1200f, 90f);

            RectTransform slabRect = CreateFull(screen, "HeadingSlab");
            slabRect.SetSiblingIndex(title.transform.GetSiblingIndex());
            var slab = slabRect.gameObject.AddComponent<HeadingSlab>();
            slab.raycastTarget = false;
            slab.Configure(title, accent, TitleAnchorGap);
            AccentTint.Mark(slab);

            if (ShowsWireCursor)
            {
                // ワイヤーは見出しの面と札の奥（左の面のすぐ手前）。
                RectTransform wireRect = CreateFull(screen, "WireCursor");
                wireRect.SetSiblingIndex(slabRect.GetSiblingIndex());
                wireRect.gameObject.AddComponent<WireCursor>().Configure(slab, (RectTransform)screen);
            }
            return title;
        }

        /// <summary>
        /// 見出しのアンカーから選んでいる項目へ、ワイヤーのカーソル（WireCursor）を張るか。横の位置がずれる項目で線が曲がって見え、札の左に物がある
        /// 画面では重なるので、今は張らない（ユーザーの要望、2027-01-01。「一旦消そう」なので部品は残す。docs/15 6.88）。
        /// </summary>
        private static readonly bool ShowsWireCursor = false;

        /// <summary>この画面ではワイヤーのカーソルを張らない（札の左に物が並ぶ画面）。</summary>
        public static void DropWireCursor(Transform screen)
        {
            WireCursor wire = screen.GetComponentInChildren<WireCursor>(true);
            if (wire != null)
            {
                Object.DestroyImmediate(wire.gameObject);
            }
        }

        // 見出しの文字の左の端から、アンカーの菱形の真ん中までの距離。
        private const float TitleAnchorGap = 46f - TitleBearing;

        // 1 文字目の字の左にある余白（斜めの字の、縦の真ん中で測った値）。引くと、字そのものが TitleLeft の線に乗る。
        private const float TitleBearing = 6f;

        /// <summary>見出しの文字 title の面（StyleTitle が作ったもの）。</summary>
        public static HeadingSlab SlabOf(Text title) =>
            System.Array.Find(title.transform.parent.GetComponentsInChildren<HeadingSlab>(true), s => s.Title == title);

        /// <summary>白い背景の上の小見出しの左に「//」の印（D-92 の T7。画面の色。AccentTint で塗る）を付ける。同じ文字を返す。</summary>
        public static Text MarkHeader(Text header, Color accent)
        {
            TitleMark mark = AddTitleMark(header, TitleMark.Shape.Slashes);
            accent.a = 1f;
            mark.color = accent;
            AccentTint.Mark(mark);
            return header;
        }

        // 文字の子に、親と同じ大きさの印を置く（印は文字の左の余白に描く）。
        private static TitleMark AddTitleMark(Text text, TitleMark.Shape shape)
        {
            var go = new GameObject("Mark", typeof(RectTransform));
            go.transform.SetParent(text.transform, false);
            var rect = (RectTransform)go.transform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.pivot = text.rectTransform.pivot;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            var mark = go.AddComponent<TitleMark>();
            mark.raycastTarget = false;
            mark.Configure(text, shape);
            return mark;
        }

        /// <summary>
        /// クリックした所の火花の層（ClickSparks。2026-11-07）。parent の最後の子として画面いっぱいに置く（クリックは受け止めない）。
        /// </summary>
        public static ClickSparks CreateClickSparks(Transform parent)
        {
            RectTransform rect = CreateFull(parent, "ClickSparks");
            rect.SetAsLastSibling();
            return rect.gameObject.AddComponent<ClickSparks>();
        }

        /// <summary>色を塗った四角（暗くする背景など）。anchorMin〜anchorMax の範囲に広げる。</summary>
        public static Image CreateFill(Transform parent, string name, Color color, Vector2 anchorMin, Vector2 anchorMax)
        {
            RectTransform rect = CreateFull(parent, name);
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            var image = rect.gameObject.AddComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        /// <summary>
        /// 説明の文（操作の説明など）text に、今の英語の文と日本語の文 japanese を持たせる（LocalizedText。オプションの LANGUAGE で
        /// 切り替わる。2026-11-03 のユーザーの要望）。同じ文字を返す。
        /// </summary>
        public static Text Localize(Text text, string japanese)
        {
            LocalizedText.Attach(text, text.text, japanese);
            return text;
        }

        /// <summary>
        /// 画面の下の操作の説明（右下に右寄せで置く。左下の札や項目と重ならないように。ユーザーの要望、2026-11-06）。english は英語、
        /// japanese は日本語の文（LocalizedText）。
        /// </summary>
        public static Text CreateHint(Transform parent, string english, string japanese)
        {
            // 下の辺だけ黒い帯にして、操作の説明を不透明な白の文字で読みやすく（ユーザーの要望、2026-11-08）。
            HintBar bar = CreateHintStrip(parent, HintStripHeight);
            Text hint = CreateText(parent, "Hint", english, 22, FontStyle.Bold, TextAnchor.LowerRight, new Vector2(1f, 0f), new Vector2(-48f, 18f),
                new Vector2(1760f, 40f), Color.white, false);
            Prompt(Localize(hint, japanese));
            bar.Configure(hint, true);
            return hint;
        }

        /// <summary>
        /// 操作の説明の文 text（LocalizedText が付いていること）を、最後に触った機器のキー ／ ボタンだけで出すようにする（U-8。docs/23 T10-4）。
        /// </summary>
        public static Text Prompt(Text text)
        {
            text.GetComponent<LocalizedText>().DevicePrompts = true;
            return text;
        }

        /// <summary>操作の説明の後ろの黒い帯の高さ（ピクセル）。</summary>
        public const float HintStripHeight = 60f;

        /// <summary>試合の画面の上に出す 1 行の文 text の後ろに、文の長さに合わせた墨の札を敷く（TextBlade）。</summary>
        public static TextBlade CreateTextBlade(Text text)
        {
            RectTransform rect = CreateFull(text.transform.parent, text.name + "Blade");
            RectTransform source = text.rectTransform;
            rect.anchorMin = source.anchorMin;
            rect.anchorMax = source.anchorMax;
            rect.pivot = source.pivot;
            rect.anchoredPosition = source.anchoredPosition;
            rect.sizeDelta = source.sizeDelta;
            rect.SetSiblingIndex(source.GetSiblingIndex());
            var blade = rect.gameObject.AddComponent<TextBlade>();
            blade.Configure(text);
            return blade;
        }

        /// <summary>
        /// 画面の下の辺の墨の帯（操作の説明を、キーの札と文字にして並べる HintBar。2026-11-08、2026-12-26）。parent の今の最後の子として置く。
        /// 上の辺の線は画面の色（AccentTint）。並べる文は HintBar.Configure で渡す。
        /// </summary>
        public static HintBar CreateHintStrip(Transform parent, float height)
        {
            RectTransform rect = CreateFull(parent, "HintStrip");
            rect.anchorMax = new Vector2(1f, 0f);
            rect.offsetMax = new Vector2(0f, height);
            var bar = rect.gameObject.AddComponent<HintBar>();
            bar.raycastTarget = false;
            return AccentTint.Mark(bar);
        }

        /// <summary>
        /// 紙の面（MainMenuPanel。docs/15 6.84）を anchorMin〜anchorMax に広げて置く。word は面に敷く文字（英字）、accent は右の縁の帯の色（実行中に
        /// AccentTint や項目の選択で変わる）。右の端が画面の端に付いていなければ試合の画面との境目に、付いていれば画面の右の端を画面の色で塗る。
        /// </summary>
        public static MainMenuPanel CreateWhitePanel(Transform parent, string name, Vector2 anchorMin, Vector2 anchorMax, string word, Color accent)
        {
            RectTransform rect = CreateFull(parent, name);
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            var panel = rect.gameObject.AddComponent<MainMenuPanel>();
            panel.raycastTarget = false;
            panel.Configure(word, anchorMax.x < 0.999f ? MainMenuPanel.EdgeSides.Right : MainMenuPanel.EdgeSides.None);
            panel.SetAccent(accent);
            return panel;
        }

        /// <summary>文字。anchor（0〜1）に pivot を合わせ、position だけずらす。</summary>
        public static Text CreateText(Transform parent, string name, string text, int size, FontStyle style, TextAnchor alignment,
            Vector2 anchor, Vector2 position, Vector2 boxSize, Color color, bool outline = true)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rect = (RectTransform)go.transform;
            rect.anchorMin = anchor;
            rect.anchorMax = anchor;
            rect.pivot = anchor;
            rect.anchoredPosition = position;
            rect.sizeDelta = boxSize;
            var label = go.AddComponent<Text>();
            label.text = text;
            label.fontSize = size;
            label.fontStyle = style;
            GameFonts.Use(label);
            label.alignment = alignment;
            label.color = color;
            label.horizontalOverflow = HorizontalWrapMode.Overflow;
            label.verticalOverflow = VerticalWrapMode.Overflow;
            label.raycastTarget = false;
            if (outline)
            {
                var effect = go.AddComponent<Outline>();
                effect.effectColor = new Color(0f, 0f, 0f, 0.65f);
                effect.effectDistance = new Vector2(2f, -2f);
            }
            return label;
        }

        /// <summary>
        /// 文字の入力欄（左に見出し、右に入力する枠）。anchor（0〜1）を基準に、左上を position に置く。キーボードで入力し、
        /// キーボード・ゲームパッドの上下で項目を移る。
        /// </summary>
        public static InputField CreateInputField(Transform parent, string name, string label, Vector2 anchor, Vector2 position, Vector2 size)
        {
            var row = new GameObject(name, typeof(RectTransform));
            row.transform.SetParent(parent, false);
            var rowRect = (RectTransform)row.transform;
            rowRect.anchorMin = rowRect.anchorMax = anchor;
            rowRect.pivot = new Vector2(0f, 1f);
            rowRect.anchoredPosition = position;
            rowRect.sizeDelta = size;
            // 見出しは白い背景の上なので黒（ネットワーク対戦の接続の画面。2026-11-08）。
            CreateText(row.transform, "Label", label, 26, FontStyle.BoldAndItalic, TextAnchor.MiddleLeft,
                new Vector2(0f, 0.5f), Vector2.zero, new Vector2(170f, size.y), Ink, false);

            var box = new GameObject("Field", typeof(RectTransform));
            box.transform.SetParent(row.transform, false);
            var boxRect = (RectTransform)box.transform;
            boxRect.anchorMin = new Vector2(0f, 0f);
            boxRect.anchorMax = new Vector2(1f, 1f);
            boxRect.offsetMin = new Vector2(180f, 0f);
            boxRect.offsetMax = Vector2.zero;
            var plate = box.AddComponent<SlantedPlate>();
            plate.Configure(Skin.Lean, 3f, Skin.Ink, Accent);
            Text text = CreateText(box.transform, "Text", string.Empty, 28, FontStyle.Bold, TextAnchor.MiddleLeft,
                new Vector2(0f, 0.5f), new Vector2(size.y * 0.25f + 16f, 0f), new Vector2(size.x - 240f, size.y), Color.white, false);
            text.supportRichText = false;
            Text placeholder = CreateText(box.transform, "Placeholder", "...", 28, FontStyle.Italic, TextAnchor.MiddleLeft,
                new Vector2(0f, 0.5f), new Vector2(size.y * 0.25f + 16f, 0f), new Vector2(size.x - 240f, size.y), new Color(1f, 1f, 1f, 0.35f), false);
            var field = box.AddComponent<InputField>();
            field.targetGraphic = plate;
            field.textComponent = text;
            field.placeholder = placeholder;
            var colors = field.colors;
            colors.highlightedColor = new Color(0.8f, 0.95f, 1f);
            colors.selectedColor = Accent;
            field.colors = colors;
            field.navigation = new Navigation { mode = Navigation.Mode.Vertical };
            // ゲームパッドでは、選んだだけでは入力を始めない（決定で始める）。
            box.AddComponent<InputFieldGamepadControl>();
            return field;
        }

        /// <summary>
        /// メニューの項目 1 つ（斜めの札、左に名前、右に使えないときの理由）。anchor（0〜1）を基準に、札の左上を position に置く。
        /// </summary>
        public static MenuOption CreateMenuItem(Transform parent, string name, string label, Vector2 anchor, Vector2 position, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rect = (RectTransform)go.transform;
            rect.anchorMin = anchor;
            rect.anchorMax = anchor;
            rect.pivot = new Vector2(0f, 1f);
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            var plate = go.AddComponent<SlantedPlate>();
            plate.Configure(Skin.Lean, 0f, Color.white, Color.clear);
            // 選んでいないときは左の端に墨の帯、選んだら少し大きくなって、名前を面に敷く。
            bool big = size.y >= 70f;
            plate.ConfigureItem(big ? 13f : 9f, big ? new Vector2(26f, 5f) : new Vector2(10f, 3f), MenuOption.WordOf(label));
            var button = go.AddComponent<Button>();
            button.transition = Selectable.Transition.None;
            button.targetGraphic = plate;
            button.navigation = new Navigation { mode = Navigation.Mode.Vertical };

            Text text = CreateText(go.transform, "Label", label, 34, FontStyle.BoldAndItalic, TextAnchor.MiddleLeft,
                new Vector2(0f, 0.5f), new Vector2(size.y * 0.35f + 26f, 0f), new Vector2(size.x - 60f, size.y), Color.white, false);
            Text note = CreateText(go.transform, "Note", string.Empty, 16, FontStyle.Bold, TextAnchor.MiddleRight,
                new Vector2(1f, 0.5f), new Vector2(-34f, 0f), new Vector2(260f, size.y), new Color(1f, 0.85f, 0.3f, 0.85f), false);
            var item = go.AddComponent<MenuOption>();
            item.Configure(plate, text, note, Accent);
            // 大きい札は、選ぶと名前も大きくなる。
            item.SetSelectedScale(big ? 1.16f : 1f);
            return item;
        }

        /// <summary>
        /// 項目の左に小さな絵（MenuIcon。D-88 の B12。選んでいる間だけ動く）を足し、名前を絵の分だけ右へずらす（メインメニュー）。
        /// </summary>
        public static MenuIcon AddMenuIcon(MenuOption option, MenuIcon.Shape shape)
        {
            var rect = (RectTransform)option.transform;
            float height = rect.sizeDelta.y;
            float size = height * 0.62f;
            var go = new GameObject("Icon", typeof(RectTransform));
            go.transform.SetParent(option.transform, false);
            var iconRect = (RectTransform)go.transform;
            iconRect.anchorMin = iconRect.anchorMax = new Vector2(0f, 0.5f);
            iconRect.pivot = new Vector2(0.5f, 0.5f);
            iconRect.sizeDelta = new Vector2(size, size);
            iconRect.anchoredPosition = new Vector2(height * 0.35f + 26f + size * 0.5f, 0f);
            var icon = go.AddComponent<MenuIcon>();
            icon.Configure(shape);
            RectTransform label = option.LabelText.rectTransform;
            label.anchoredPosition += new Vector2(size + 18f, 0f);
            label.sizeDelta -= new Vector2(size + 18f, 0f);
            return icon;
        }

        /// <summary>
        /// 文字の演出（D-90。2026-11-08）の W17（chevrons なら、名前の前に項目の色の「›››」を出し、名前を右へ寄せる）と W16（subJapanese が
        /// 空でなければ、札の右に小さな説明をすべり出させる。英語の設定では subEnglish）を付ける。W1・W2 はどの項目にも MenuOption が付ける。
        /// 大きさは見本のページの札（高さ 58）を基準に、札の高さに合わせる。
        /// </summary>
        public static void AddTextMotion(MenuOption option, bool chevrons, string subEnglish = "", string subJapanese = "")
        {
            var rect = (RectTransform)option.transform;
            float height = rect.sizeDelta.y;
            float unit = height / 58f;
            // すでに付いているものは付け直さない（ほかの画面の札にまとめて付けるとき。2026-11-12）。
            ChevronMarks marks = option.Chevrons;
            if (chevrons && marks == null)
            {
                var go = new GameObject("Chevrons", typeof(RectTransform));
                go.transform.SetParent(option.transform, false);
                var marksRect = (RectTransform)go.transform;
                // 高さは札に合わせる（待機所は項目が多いと札を低くする。2026-11-09）。
                marksRect.anchorMin = new Vector2(0f, 0f);
                marksRect.anchorMax = new Vector2(0f, 1f);
                marksRect.pivot = new Vector2(0f, 0.5f);
                marksRect.sizeDelta = new Vector2(ChevronMarks.WidthFor(height), 0f);
                // 名前の書き出しより少し左から（名前は ›› の分だけ右へ寄る）。
                marksRect.anchoredPosition = new Vector2(option.LabelText.rectTransform.anchoredPosition.x - 12f * unit, 0f);
                marks = go.AddComponent<ChevronMarks>();
                marks.raycastTarget = false;
                marks.color = option.Accent;
            }
            Text sub = option.Sub;
            if (sub == null && !string.IsNullOrEmpty(subJapanese))
            {
                // 初めは見えない（濃さは文字の色に持つ。選んだときに MenuOption が濃くする）。
                Color hidden = option.Accent;
                hidden.a = 0f;
                sub = Localize(CreateText(option.transform, "Sub", subEnglish, 18, FontStyle.Bold, TextAnchor.MiddleRight, new Vector2(1f, 0.5f),
                    new Vector2(-(height * Skin.Lean * 0.5f + 36f * unit), 0f), new Vector2(300f, height), hidden, false), subJapanese);
            }
            option.ConfigureTextMotion(marks, sub);
        }

        /// <summary>
        /// 札の右の小さな説明を、選んだときの名前（「›››」の分だけ右へ寄る）の右の空きに収める（文字を小さくする。いちばん小さくしても入らない言語では出さない。
        /// 2026-12-26: NETWORK の名前に説明が重なっていた）。名前が決まっている項目に使う。
        /// </summary>
        public static void FitSubBesideName(MenuOption option)
        {
            Text sub = option.Sub;
            LocalizedText texts = sub != null ? sub.GetComponent<LocalizedText>() : null;
            if (texts == null)
            {
                return;
            }
            var plate = (RectTransform)option.transform;
            float height = plate.sizeDelta.y;
            RectTransform name = option.LabelText.rectTransform;
            float nameEnd = name.anchoredPosition.x + MenuOption.ChevronShiftFor(height) + option.LabelText.preferredWidth;
            float room = plate.sizeDelta.x + sub.rectTransform.anchoredPosition.x - nameEnd - SubGap;
            int english = SizeInRoom(sub, GameFonts.LatinBold, texts.English, room);
            int japanese = SizeInRoom(sub, GameFonts.JapaneseBold, texts.Japanese, room);
            texts.Set(english > 0 ? texts.English : string.Empty, japanese > 0 ? texts.Japanese : string.Empty);
            sub.fontSize = Mathf.Min(english > 0 ? english : SubSize, japanese > 0 ? japanese : SubSize);
        }

        // 小さな説明のいつもの大きさ・いちばん小さい大きさと、名前との間。
        private const int SubSize = 18;
        private const int SmallestSub = 14;
        private const float SubGap = 14f;

        // 文 text が room の幅に収まる文字の大きさ（収まらなければ 0）。
        private static int SizeInRoom(Text text, Font font, string value, float room)
        {
            TextGenerationSettings settings = text.GetGenerationSettings(Vector2.zero);
            settings.font = font;
            settings.scaleFactor = 1f;
            for (int size = SubSize; size >= SmallestSub; size--)
            {
                settings.fontSize = size;
                if (text.cachedTextGeneratorForLayout.GetPreferredWidth(value, settings) <= room)
                {
                    return size;
                }
            }
            return 0;
        }

        /// <summary>
        /// メインメニューのボタンの演出のうち、札の右の小さな説明（W16）と項目ごとの絵（B12）を除いたものを付ける（2026-11-12 のユーザーの
        /// 要望: ほかの画面のボタンにも）。名前の前の「›››」（W17）、同じ並びのほかの札を選んでいる間は暗く下げる（B13。recedeAlpha は下げた
        /// 濃さ）、導火線の光を札の色に（B1）。どれもすでに付いていれば付け直さない。B2・B3・B5・B9・B10・W1・W2 は MenuOption がどの札にも付ける。
        /// 「›››」で名前が右へ寄っても札からはみ出さないように、名前を縮めて収める（大きさを合わせる名前は、寄る分だけ枠を狭める）。
        /// </summary>
        public static void ApplyMainMenuEffects(MenuOption option, float recedeAlpha)
        {
            InkPlate(option.gameObject);
            bool hadChevrons = option.Chevrons != null;
            AddTextMotion(option, true);
            if (!option.Recedes)
            {
                option.SetRecede(true, recedeAlpha);
            }
            if (!option.AccentFuse)
            {
                option.SetAccent(option.Accent, true);
            }
            if (hadChevrons)
            {
                return;
            }
            Text label = option.LabelText;
            if (label.resizeTextForBestFit)
            {
                float shift = MenuOption.ChevronShiftFor(((RectTransform)option.transform).sizeDelta.y);
                label.rectTransform.sizeDelta -= new Vector2(shift, 0f);
            }
            else
            {
                option.SetShrinkToFit(true);
            }
        }

        /// <summary>
        /// 一覧の画面のタブ（docs/15 6.84）: 名前の文字（Button つき。押すと切り替える。上下の移動では止まらない）を左から並べ、後ろにタブの札
        /// （TabBlade）を敷く。今のタブは、画面が返り値 blade の RectTransform を文字の位置と幅に置いて伝える。並べた文字を tabs に返す。
        /// </summary>
        public static TabBlade CreateTabs(Transform parent, string[] names, int fontSize, Color accent, out Object[] tabs)
        {
            RectTransform line = CreateFull(parent, "TabLine");
            line.anchorMin = line.anchorMax = new Vector2(0f, 1f);
            line.pivot = new Vector2(0f, 0.5f);
            var blade = line.gameObject.AddComponent<TabBlade>();
            var texts = new Text[names.Length];
            tabs = new Object[names.Length];
            float x = TabLeft + TabBlade.Padding;
            for (int i = 0; i < names.Length; i++)
            {
                Text tab = CreateText(parent, $"Tab{names[i].Replace(" ", string.Empty)}", names[i], fontSize, FontStyle.BoldAndItalic,
                    TextAnchor.MiddleCenter, new Vector2(0f, 1f), Vector2.zero, Vector2.zero, Ink, false);
                float width = Mathf.Ceil(tab.preferredWidth) + 4f;
                tab.rectTransform.pivot = new Vector2(0f, 0.5f);
                tab.rectTransform.anchoredPosition = new Vector2(x, -TabMiddle);
                tab.rectTransform.sizeDelta = new Vector2(width, TabBlade.BladeHeight);
                x += width + TabBlade.Padding * 2f + TabGap;
                tab.raycastTarget = true;
                Button button = tab.gameObject.AddComponent<Button>();
                button.transition = Selectable.Transition.None;
                button.navigation = new Navigation { mode = Navigation.Mode.None };
                tab.gameObject.AddComponent<TabInk>().Configure(blade, i);
                texts[i] = tab;
                tabs[i] = tab;
            }
            line.anchoredPosition = texts[0].rectTransform.anchoredPosition;
            line.sizeDelta = new Vector2(texts[0].rectTransform.sizeDelta.x, TabBlade.BladeHeight);
            blade.Configure(texts, accent);
            return blade;
        }

        // タブの札の左の端・真ん中の高さ（画面の上の端から）・札の間。
        private const float TabLeft = 110f;
        private const float TabMiddle = 178f;
        private const float TabGap = 4f;

        /// <summary>
        /// 札 plate の上の文字と印に、面の明るさに合わせて色を直す部品（PlateInk）を付ける。どれも「暗い札の上の色」で塗っておけばよい。
        /// 札の中に別の札があれば、その中は内側の札に合わせる。
        /// </summary>
        public static void InkPlate(GameObject plate)
        {
            foreach (Graphic graphic in plate.GetComponentsInChildren<Graphic>(true))
            {
                if (graphic is Text)
                {
                    // 面は平らな色なので、文字に暗い縁は付けない（墨の文字が二重に見える）。
                    foreach (Shadow shadow in graphic.GetComponents<Shadow>())
                    {
                        Object.DestroyImmediate(shadow);
                    }
                    PlateInk.Attach(graphic);
                }
                else if (graphic is MenuIcon || graphic is ChevronMarks)
                {
                    PlateInk.Attach(graphic, true);
                }
            }
        }

        /// <summary>
        /// 「はい」「いいえ」の確認（ConfirmDialog。ゲームの終了と、ショップの購入の前。ユーザーの要望、2026-10-20・12-25）: 画面全体を暗くし（クリックを通さない）、真ん中の
        /// 斜めの札に文と、「はい」「いいえ」の 2 つの札。ほかの画面より手前に出すため、
        /// Canvas の最後に作る。
        /// </summary>
        public static ConfirmDialog CreateConfirmDialog(Transform canvas, string name, Color accent)
        {
            RectTransform root = CreateFull(canvas, name);
            Image dim = CreateFill(root, "Dim", new Color(0f, 0f, 0f, 0.72f), Vector2.zero, Vector2.one);
            dim.raycastTarget = true;
            var panel = new GameObject("Panel", typeof(RectTransform));
            panel.transform.SetParent(root, false);
            var panelRect = (RectTransform)panel.transform;
            panelRect.anchorMin = panelRect.anchorMax = panelRect.pivot = new Vector2(0.5f, 0.5f);
            panelRect.sizeDelta = new Vector2(1060f, 360f);
            var plate = panel.AddComponent<SlantedPlate>();
            // 中は不透明な紙、文字は墨（ユーザーの要望、2026-11-08）。縁は開いた側のイメージカラー。
            plate.Configure(Skin.Lean, 9f, Color.white, accent);
            Text message = CreateText(panel.transform, "Message", ConfirmDialog.QuitJapanese, 40, FontStyle.Bold,
                TextAnchor.MiddleCenter, new Vector2(0.5f, 1f), new Vector2(0f, -44f), new Vector2(980f, 122f), Ink, false);
            message.supportRichText = true;
            MenuOption yes = CreateMenuItem(panel.transform, "Yes", "はい", new Vector2(0.5f, 0f), new Vector2(-330f, 150f), new Vector2(300f, 76f));
            MenuOption no = CreateMenuItem(panel.transform, "No", "いいえ", new Vector2(0.5f, 0f), new Vector2(50f, 150f), new Vector2(300f, 76f));
            yes.SetSelectedShift(new Vector2(0f, 6f));
            no.SetSelectedShift(new Vector2(0f, 6f));
            yes.SetTone(MenuOption.PlateTone.Window);
            no.SetTone(MenuOption.PlateTone.Window);
            yes.SetAccent(accent, true);
            no.SetAccent(accent, true);
            var dialog = root.gameObject.AddComponent<ConfirmDialog>();
            SandboxWireSceneBuilder.SetReference(dialog, "_message", message);
            SandboxWireSceneBuilder.SetReference(dialog, "_yes", yes);
            SandboxWireSceneBuilder.SetReference(dialog, "_no", no);
            root.gameObject.SetActive(false);
            return dialog;
        }

        /// <summary>
        /// キャラクター選択の札（縦長の斜めの札に、ロゴと名前。選んでいるときは上へ出る）。anchor を基準に、札の左上を position に置く。
        /// </summary>
        public static MenuOption CreateCharacterCard(Transform parent, string name, Texture2D logo, string displayName, Vector2 anchor,
            Vector2 position, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rect = (RectTransform)go.transform;
            rect.anchorMin = anchor;
            rect.anchorMax = anchor;
            rect.pivot = new Vector2(0f, 1f);
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            var plate = go.AddComponent<SlantedPlate>();
            plate.Configure(0.12f, 0f, Color.white, Color.clear);
            var button = go.AddComponent<Button>();
            button.transition = Selectable.Transition.None;
            button.targetGraphic = plate;
            button.navigation = new Navigation { mode = Navigation.Mode.Horizontal };

            var logoGo = new GameObject("Logo", typeof(RectTransform));
            logoGo.transform.SetParent(go.transform, false);
            var logoRect = (RectTransform)logoGo.transform;
            logoRect.anchorMin = logoRect.anchorMax = logoRect.pivot = new Vector2(0.5f, 1f);
            float logoSize = size.x * 0.62f;
            logoRect.anchoredPosition = new Vector2(size.y * 0.12f * 0.5f, -26f);
            logoRect.sizeDelta = new Vector2(logoSize, logoSize);
            var image = logoGo.AddComponent<RawImage>();
            image.texture = logo;
            image.raycastTarget = false;

            Text text = CreateText(go.transform, "Name", displayName, 24, FontStyle.BoldAndItalic, TextAnchor.MiddleCenter,
                new Vector2(0.5f, 0f), new Vector2(0f, 30f), new Vector2(size.x - 20f, 40f), Color.white);
            var option = go.AddComponent<MenuOption>();
            option.Configure(plate, text, null, Accent);
            option.SetSelectedShift(new Vector2(0f, 16f));
            return option;
        }

        /// <summary>
        /// 結果の画面の項目（docs/15 T6-8。REMATCH、CHARACTER SELECT、MAIN MENU を画面の下に横に並べる）。controls は IMatchControls、
        /// hud は結果を出しているかを知る MatchHud。
        /// </summary>
        public static ResultsMenu CreateResultsMenu(MonoBehaviour controls, MatchHud hud, InputActionAsset inputActions)
        {
            // 結果を出している間に止める、試合中の表示（画面に描く表示。結果の表 MatchHud と、タイムアタックの結果 TimeAttackHud と、
            // 版の表示は残す）。
            var huds = new System.Collections.Generic.List<Object>();
            foreach (MonoBehaviour behaviour in Object.FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include, FindObjectsSortMode.InstanceID))
            {
                System.Type type = behaviour.GetType();
                if (type.Namespace == typeof(MatchHud).Namespace && type != typeof(MatchHud) && type != typeof(TimeAttackHud)
                    && type.GetMethod("OnGUI", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public) != null)
                {
                    huds.Add(behaviour);
                }
            }
            Canvas canvas = CreateCanvas("ResultsMenu", 15);
            RectTransform panel = CreateFull(canvas.transform, "Panel");
            var bottom = new Vector2(0.5f, 0f);
            // 札の幅は、横に広い字体（Orbitron）の「CHARACTER SELECT」が収まる大きさ（D-77）。
            var size = new Vector2(520f, 72f);
            const float gap = 24f;
            float left = -(size.x * 3f + gap * 2f) * 0.5f;
            MenuOption rematch = CreateMenuItem(panel, "Rematch", "REMATCH", bottom, new Vector2(left, 150f), size);
            MenuOption characters = CreateMenuItem(panel, "CharacterSelect", "CHARACTER SELECT", bottom, new Vector2(left + size.x + gap, 150f), size);
            MenuOption menu = CreateMenuItem(panel, "MainMenu", "MAIN MENU", bottom, new Vector2(left + (size.x + gap) * 2f, 150f), size);
            foreach (MenuOption option in new[] { rematch, characters, menu })
            {
                // 上で右上の EXIT へ移れるように、向きは自動（押せない札は飛ばす）。
                option.Button.navigation = new Navigation { mode = Navigation.Mode.Automatic };
                option.SetSelectedShift(new Vector2(0f, 12f));
                // 試合の画面の上なので、選んでいない札は白・選んだ札は画面の色。選んでいない札も暗くしない（2026-12-22 の要望）。
                option.SetTone(MenuOption.PlateTone.Scene);
                option.SetRecede(true, 1f);
                ApplyMainMenuEffects(option, 1f);
            }
            // 右上の EXIT（ネットワーク対戦だけ。自分だけ部屋を出る。2026-11-03 のユーザーの要望）: 左に印（ドアと矢印）、右に EXIT。
            var exitSize = new Vector2(250f, 64f);
            MenuOption exit = CreateMenuItem(panel, "Exit", "EXIT", Vector2.one, new Vector2(-exitSize.x - 40f, -32f), exitSize);
            exit.Button.navigation = new Navigation { mode = Navigation.Mode.Automatic };
            exit.SetSelectedShift(new Vector2(-10f, 0f));
            RectTransform exitLabel = exit.LabelText.rectTransform;
            exitLabel.anchoredPosition += new Vector2(50f, 0f);
            var iconObject = new GameObject("Icon", typeof(RectTransform));
            iconObject.transform.SetParent(exit.transform, false);
            var iconRect = (RectTransform)iconObject.transform;
            iconRect.anchorMin = iconRect.anchorMax = new Vector2(0f, 0.5f);
            iconRect.pivot = new Vector2(0f, 0.5f);
            iconRect.anchoredPosition = new Vector2(exitSize.y * 0.35f + 18f, 0f);
            iconRect.sizeDelta = new Vector2(46f, 46f);
            var exitIcon = iconObject.AddComponent<RawImage>();
            exitIcon.raycastTarget = false;
            exit.SetTone(MenuOption.PlateTone.Scene);
            // メインメニューと同じ「›››」・導火線の色（2026-11-12）。
            ApplyMainMenuEffects(exit, 1f);
            // 案内の文字は、遊んでいるモードのイメージカラー（ResultsMenu が開くときに塗る。2026-11-08）。
            Text note = AccentTint.Mark(CreateText(panel, "Note", string.Empty, 24, FontStyle.BoldAndItalic, TextAnchor.MiddleCenter,
                bottom, new Vector2(0f, 52f), new Vector2(1400f, 40f), Accent, false));
            CreateTextBlade(note);
            CreateClickSparks(panel);

            var results = canvas.gameObject.AddComponent<ResultsMenu>();
            SandboxWireSceneBuilder.SetReference(results, "_controls", controls);
            SandboxWireSceneBuilder.SetReference(results, "_hud", hud);
            SandboxWireSceneBuilder.SetReference(results, "_inputActions", inputActions);
            SandboxWireSceneBuilder.SetReference(results, "_panel", panel.gameObject);
            SandboxWireSceneBuilder.SetReference(results, "_rematch", rematch);
            SandboxWireSceneBuilder.SetReference(results, "_characterSelect", characters);
            SandboxWireSceneBuilder.SetReference(results, "_menu", menu);
            SandboxWireSceneBuilder.SetReference(results, "_exit", exit);
            SandboxWireSceneBuilder.SetReference(results, "_exitIcon", exitIcon);
            SandboxWireSceneBuilder.SetReference(results, "_note", note);
            SandboxWireSceneBuilder.SetReferenceArray(results, "_hideDuringResults", huds.ToArray());
            return results;
        }

        /// <summary>
        /// 一時停止のメニュー（Esc かゲームパッドの Start。RESUME、RESET POSITION、BACK TO MENU）。オフラインの試合と検証用のシーンに置く
        /// （runner は IPauseTarget）。
        /// </summary>
        public static PauseMenu CreatePauseMenu(MonoBehaviour runner, InputActionAsset inputActions)
        {
            // ほかのすべての画面（結果の画面・試合の表示）より手前（2026-11-08）。
            Canvas canvas = CreateCanvas("PauseMenu", 100);
            RectTransform panel = CreateFull(canvas.transform, "Panel");
            CreateFill(panel, "Dim", new Color(0f, 0f, 0f, 0.55f), Vector2.zero, Vector2.one);
            CreateText(panel, "Title", "PAUSE", 72, FontStyle.BoldAndItalic, TextAnchor.MiddleCenter,
                new Vector2(0.5f, 0.5f), new Vector2(0f, 220f), new Vector2(800f, 100f), Color.white);
            var center = new Vector2(0.5f, 0.5f);
            var size = new Vector2(520f, 72f);
            MenuOption resume = CreateMenuItem(panel, "Resume", "RESUME", center, new Vector2(-260f, 110f), size);
            MenuOption reset = CreateMenuItem(panel, "ResetPosition", "RESET POSITION", center, new Vector2(-260f, 20f), size);
            MenuOption menu = CreateMenuItem(panel, "BackToMenu", "BACK TO MENU", center, new Vector2(-260f, -70f), size);
            foreach (MenuOption option in new[] { resume, reset, menu })
            {
                // 墨の面の上なので、選んでいない札は少し明るい墨・選んだ札は画面の色（白い裏の札）。
                option.SetTone(MenuOption.PlateTone.Dark);
                option.SetRecede(true, 0.86f);
                ApplyMainMenuEffects(option, 0.86f);
            }
            // 操作の説明は、ほかの画面の下の帯と同じキーの札で並べる（帯はなし）。
            RectTransform hintArea = CreateFull(panel, PauseMenu.HintName);
            hintArea.anchorMin = hintArea.anchorMax = new Vector2(0.5f, 0.5f);
            hintArea.anchoredPosition = new Vector2(0f, -196f);
            hintArea.sizeDelta = new Vector2(900f, HintStripHeight);
            hintArea.gameObject.AddComponent<CanvasGroup>().blocksRaycasts = false;
            var hints = hintArea.gameObject.AddComponent<HintBar>();
            hints.Configure(Prompt(Localize(CreateText(hintArea, "Text", "Esc / Start: close    Enter / A: OK", 20, FontStyle.Bold, TextAnchor.MiddleCenter,
                new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(900f, 40f), Color.white, false),
                "Esc ／ Start: 閉じる　　Enter ／ A: 決定")), false);
            CreateClickSparks(panel);

            var pause = canvas.gameObject.AddComponent<PauseMenu>();
            SandboxWireSceneBuilder.SetReference(pause, "_runner", runner);
            SandboxWireSceneBuilder.SetReference(pause, "_inputActions", inputActions);
            SandboxWireSceneBuilder.SetReference(pause, "_panel", panel.gameObject);
            SandboxWireSceneBuilder.SetReference(pause, "_resume", resume);
            SandboxWireSceneBuilder.SetReference(pause, "_reset", reset);
            SandboxWireSceneBuilder.SetReference(pause, "_menu", menu);
            return pause;
        }
    }
}
