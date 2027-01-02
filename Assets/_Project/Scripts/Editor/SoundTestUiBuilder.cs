using Airerage.Runtime.Audio;
using Airerage.Runtime.Flow;
using Airerage.Runtime.UI;
using Airerage.Runtime.UI.Shapes;
using UnityEngine;
using UnityEngine.UI;

namespace Airerage.Editor
{
    /// <summary>
    /// サウンドテスト（docs/23 T10-29。オプションの GENERAL の SOUND TEST）の画面を作る。ショップと同じ並び: 左にメインメニューと同じ白い背景と
    /// 見出し、タブ（MUSIC・SOUNDS）と行のスクロール。右に見出しの札と説明の札、右下に再生中の札（暗い斜めの札に、曲の名前・音の大きさの棒・
    /// 前奏とループの帯・時間と流し方）。イメージカラーは OPTIONS の色。
    /// </summary>
    internal static class SoundTestUiBuilder
    {
        // 行の札の大きさ（ショップと同じ）。
        private static readonly Vector2 RowSize = new Vector2(760f, 64f);

        // タブの字の大きさ（ショップと同じ）。

        // 右下の再生中の札。
        private static readonly Vector2 NowSize = new Vector2(780f, 318f);

        public static SoundTestScreen Create(Transform canvas, MusicCue title, MusicCue select, StageCatalog stages)
        {
            Color accent = MenuUiBuilder.OptionsAccent;
            RectTransform panel = MenuUiBuilder.CreateFull(canvas, "SoundTest");
            MainMenuPanel side = MenuUiBuilder.CreateWhitePanel(panel, "Side", Vector2.zero, new Vector2(0.56f, 1f), "SOUND TEST", accent);
            MenuUiBuilder.StyleTitle(MenuUiBuilder.CreateText(panel, "Title", "SOUND TEST", 56, FontStyle.BoldAndItalic, TextAnchor.UpperLeft,
                new Vector2(0f, 1f), new Vector2(90f, -64f), new Vector2(1200f, 90f), MenuUiBuilder.Ink, false), accent);

            // タブ（押すと切り替える。← → ／ LB RB でも）。
            string[] tabNames = SoundTestScreen.TabNames;
            TabBlade line = MenuUiBuilder.CreateTabs(panel, tabNames, 20, accent, out Object[] tabs);

            // 行のスクロール（ショップと同じ位置）。
            RectTransform content = OnlineMenuUiBuilder.CreateScrollArea(panel, new Vector2(44f, -214f), new Vector2(900f, 700f), out ScrollRect scroll, 24f);
            scroll.name = "SoundScroll";
            scroll.gameObject.AddComponent<ScrollToSelection>();
            MenuOption template = MenuUiBuilder.CreateMenuItem(content, "RowTemplate", "TRACK", new Vector2(0f, 1f), Vector2.zero, RowSize);
            template.LabelText.fontSize = 24;
            template.SetShrinkToFit(true);
            template.SetRecede(true, 0.82f);
            template.SetAccent(accent, true);
            MenuUiBuilder.AddTextMotion(template, true, "0:00", "0:00");

            // 右: 見出しの札と説明の札（ショップと同じ位置）。
            HeadingPlate heading = MenuUiBuilder.CreateHeadingPlate(panel, "Heading", 0.8f, 0f, 116f, 64, 900f, 46f);
            DescriptionPlate description = MenuUiBuilder.CreateDescriptionPlate(panel, "DescriptionPlate", new Vector2(1f, 0.7f), new Vector2(-80f, 0f),
                840f, 22, false);

            // 右下: 再生中の札。
            RectTransform now = MenuUiBuilder.CreateFull(panel, "NowPlaying");
            now.anchorMin = now.anchorMax = new Vector2(1f, 0f);
            now.pivot = new Vector2(1f, 0f);
            now.anchoredPosition = new Vector2(-110f, 140f);
            now.sizeDelta = NowSize;
            var plate = now.gameObject.AddComponent<SlantedPlate>();
            plate.Configure(0.16f, 4f, Skin.Ink, accent);
            plate.ConfigureBack(1f, new Vector2(-12f, -10f));
            plate.raycastTarget = false;
            const float inner = 64f;
            float innerWidth = NowSize.x - inner - 70f;
            Text caption = MenuUiBuilder.CreateText(now, "Caption", "NOW PLAYING", 18, FontStyle.BoldAndItalic, TextAnchor.UpperLeft,
                new Vector2(0f, 1f), new Vector2(inner, -16f), new Vector2(300f, 26f), accent, false);
            MenuUiBuilder.Localize(caption, "再生中");
            Text nowTitle = MenuUiBuilder.CreateText(now, "TrackName", "— NOT PLAYING —", 32, FontStyle.BoldAndItalic, TextAnchor.UpperLeft,
                new Vector2(0f, 1f), new Vector2(inner - 4f, -44f), new Vector2(innerWidth, 44f), Color.white, false);
            nowTitle.resizeTextForBestFit = true;
            nowTitle.resizeTextMinSize = 18;
            nowTitle.resizeTextMaxSize = 32;
            nowTitle.horizontalOverflow = HorizontalWrapMode.Wrap;

            RectTransform bars = MenuUiBuilder.CreateFull(now, "Spectrum");
            bars.anchorMin = bars.anchorMax = new Vector2(0f, 1f);
            bars.pivot = new Vector2(0f, 1f);
            bars.anchoredPosition = new Vector2(inner - 22f, -98f);
            bars.sizeDelta = new Vector2(innerWidth, 112f);
            var spectrum = bars.gameObject.AddComponent<SpectrumBars>();
            spectrum.Configure(28, 0.16f, accent);

            RectTransform band = MenuUiBuilder.CreateFull(now, "Timeline");
            band.anchorMin = band.anchorMax = new Vector2(0f, 1f);
            band.pivot = new Vector2(0f, 1f);
            band.anchoredPosition = new Vector2(inner - 30f, -228f);
            band.sizeDelta = new Vector2(innerWidth, 16f);
            var timeline = band.gameObject.AddComponent<TrackTimeline>();
            timeline.Configure(0.6f, accent);

            Text time = MenuUiBuilder.CreateText(now, "Time", "0:00 / 0:00", 24, FontStyle.BoldAndItalic, TextAnchor.MiddleLeft,
                new Vector2(0f, 0f), new Vector2(inner - 38f, 22f), new Vector2(240f, 40f), Color.white, false);
            Text info = MenuUiBuilder.CreateText(now, "Info", "REPEAT ONE　×1.0　LOOP 0", 19, FontStyle.BoldAndItalic, TextAnchor.MiddleRight,
                new Vector2(1f, 0f), new Vector2(-56f, 22f), new Vector2(innerWidth - 240f, 40f), new Color(1f, 1f, 1f, 0.78f), false);
            info.resizeTextForBestFit = true;
            info.resizeTextMinSize = 12;
            info.resizeTextMaxSize = 19;
            info.horizontalOverflow = HorizontalWrapMode.Wrap;

            MenuUiBuilder.CreateHint(panel, SoundTestScreen.HintEnglish, SoundTestScreen.HintJapanese);

            var screen = panel.gameObject.AddComponent<SoundTestScreen>();
            SandboxWireSceneBuilder.SetReference(screen, "_template", template);
            SandboxWireSceneBuilder.SetReference(screen, "_content", content);
            SandboxWireSceneBuilder.SetReferenceArray(screen, "_tabs", tabs);
            SandboxWireSceneBuilder.SetReference(screen, "_tabLine", line.rectTransform);
            SandboxWireSceneBuilder.SetReference(screen, "_heading", heading);
            SandboxWireSceneBuilder.SetReference(screen, "_description", description);
            SandboxWireSceneBuilder.SetReference(screen, "_panel", side);
            SandboxWireSceneBuilder.SetReference(screen, "_titleCue", title);
            SandboxWireSceneBuilder.SetReference(screen, "_selectCue", select);
            SandboxWireSceneBuilder.SetReference(screen, "_stages", stages);
            SandboxWireSceneBuilder.SetReference(screen, "_nowTitle", nowTitle);
            SandboxWireSceneBuilder.SetReference(screen, "_nowTime", time);
            SandboxWireSceneBuilder.SetReference(screen, "_nowInfo", info);
            SandboxWireSceneBuilder.SetReference(screen, "_timeline", timeline);
            SandboxWireSceneBuilder.SetReference(screen, "_spectrum", spectrum);
            panel.gameObject.SetActive(false);
            return screen;
        }
    }
}
