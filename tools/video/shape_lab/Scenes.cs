// 見本にできる場面の一覧（ゲームの中の、時刻だけから描く演出を、そのまま呼ぶ）。
using System;
using Airerage.Runtime.UI;
using Airerage.Runtime.UI.Shapes;
using UnityEngine;

public static class Scenes
{
    /// <summary>何も描いていない所の色（ゲームでは後ろの 3D の画面）。</summary>
    public static Color Ground = new Color(0.36f, 0.45f, 0.58f);

    public static Action<ShapeBrush, float, float> Create(string name)
    {
        switch (name)
        {
            case "letters":
                return Letters;
            case "title":
                return Title();
            case "dive":
                return Dive();
            case "cascade":
                return Cascade();
            case "gust":
                return Gust();
            default:
                throw new ArgumentException($"場面がない: {name}");
        }
    }

    // タイトル: 前奏の演出 → 窓が開いて、帯・ロゴ・案内（TitleStage と TitleLogo と同じ順に重ねる）。
    private static Action<ShapeBrush, float, float> Title()
    {
        const float Seconds = 0.51045f;
        var opening = new TitleOpening();
        var idle = new TitleIdle();
        TitleLogoPainter logo = null;
        return (brush, width, beat) =>
        {
            logo ??= new TitleLogoPainter(brush);
            TitleOpening.Placement at = Logo;
            idle.Paint(brush, width, beat - TitleOpening.BandAt, beat - TitleOpening.PromptAt, beat, at.Center.y, 440f);
            opening.PaintStage(brush, width, beat, at, true);
            if (beat >= TitleOpening.ConnectAt)
            {
                brush.Save();
                brush.Move(at.Center);
                brush.Scale(at.Scale, -at.Scale);
                brush.Move(-TitleLogoShape.Bounds.center);
                logo.Paint(TitleLogoTimeline.ConnectAt + (beat - TitleOpening.ConnectAt) * Seconds, beat, Color.white, new Color(0.22f, 0.784f, 1f));
                brush.Restore();
            }
        };
    }

    // タイトルのロゴの場所（FlowSceneBuilder の Logo と同じ: 幅 1180・高さ 200 の枠に収め、真ん中は画面の下から 60%）。
    private static TitleOpening.Placement Logo
    {
        get
        {
            Rect bounds = TitleLogoShape.Bounds;
            return new TitleOpening.Placement(new Vector2(0f, 108f), Mathf.Min(1180f / bounds.width, 200f / bounds.height));
        }
    }

    // ---- 画面の切り替え（前後の画面は、置き場所だけの仮の絵） ----

    private static readonly Color Blue = new Color(0.38f, 0.62f, 1f);

    private static void FakeMenu(ShapeBrush b, float width, Color accent, float t, float from)
    {
        float left = -width * 0.5f;
        float edge = left + width * 0.42f;
        float band = left + width * 0.21f;
        Color pale = Color.Lerp(accent, Color.white, 0.55f);
        b.Rect(0f, 0f, 0f, 0f, accent);
        Column(b, left - 300f, edge, pale);
        Column(b, left - 300f, band, new Color(0.95f, 0.96f, 0.975f));
        Column(b, band, band + 9f, accent);
        b.Text("MAIN MENU", left + 90f - 700f * (1f - UiEase.Glide(UiEase.Span(t, from, 0.4f))), 430f, 54f, 0f, new Color(0.1f, 0.12f, 0.2f));
        for (int i = 0; i < 6; i++)
        {
            float x = left + 390f - 900f * (1f - UiEase.Glide(UiEase.Span(t, from + 0.03f + i * 0.028f, 0.42f)));
            b.Slant(x, 274f - i * 88f, 560f, 72f, 0.3f, i == 0 ? new Color(0.05f, 0.1f, 0.18f) : new Color(0.3f, 0.35f, 0.45f));
        }
        b.Slant(width * 0.27f + 900f * (1f - UiEase.Glide(UiEase.Span(t, from + 0.08f, 0.45f))), 120f, 560f, 170f, 0.3f, Color.white);
    }

    private static void FakeSelect(ShapeBrush b, float width, Color accent)
    {
        float left = -width * 0.5f;
        Column(b, left - 300f, left + width * 0.42f, new Color(0.95f, 0.96f, 0.975f));
        for (int i = 0; i < 8; i++)
        {
            b.Slant(left + 330f, 330f - i * 92f, 430f, 78f, 0f, new Color(0.2f, 0.25f, 0.4f));
        }
        b.Regular(new Vector2(width * 0.2f, 0f), 260f, 4, 90f, accent);
    }

    private static void Column(ShapeBrush b, float x0, float x1, Color color)
    {
        const float R = 560f * ScreenCuts.Slant;
        b.Quad(new Vector2(x0 - R, -560f), new Vector2(x1 - R, -560f), new Vector2(x1 + R, 560f), new Vector2(x0 + R, 560f), color);
    }

    private static Action<ShapeBrush, float, float> Dive()
    {
        Action<ShapeBrush, float, float> title = Title();
        var cut = new DiveCut();
        return (brush, width, t) =>
        {
            Vector2 anchor = new Vector2(437f, 108f);
            float left = -width * 0.5f;
            if (t < DiveCut.Covered)
            {
                brush.Save();
                brush.Move(anchor);
                brush.Scale(1f + 0.5f * UiEase.InCubic(UiEase.Span(t, 0f, 0.3f)));
                brush.Move(-anchor);
                title(brush, width, 30f + t / 0.51f);
                brush.Restore();
                if (t >= 0f)
                {
                    cut.PaintGrow(brush, width, t, anchor);
                }
                return;
            }
            FakeMenu(brush, width, Blue, t, 10f);
            cut.PaintSheet(brush, width, t, left + width * 0.21f, left + width * 0.42f, Color.Lerp(Blue, Color.white, 0.55f), Blue);
            brush.Save();
            brush.Restore();
            Items(brush, width, t, DiveCut.Covered + 0.04f);
        };
    }

    private static void Items(ShapeBrush b, float width, float t, float from)
    {
        float left = -width * 0.5f;
        b.Text("MAIN MENU", left + 90f - 700f * (1f - UiEase.Glide(UiEase.Span(t, from, 0.4f))), 430f, 54f, 0f, new Color(0.1f, 0.12f, 0.2f));
        for (int i = 0; i < 6; i++)
        {
            float x = left + 390f - 900f * (1f - UiEase.Glide(UiEase.Span(t, from + 0.03f + i * 0.028f, 0.42f)));
            b.Slant(x, 274f - i * 88f, 560f, 72f, 0.3f, i == 0 ? new Color(0.05f, 0.1f, 0.18f) : new Color(0.3f, 0.35f, 0.45f));
        }
        b.Slant(width * 0.27f + 900f * (1f - UiEase.Glide(UiEase.Span(t, from + 0.08f, 0.45f))), 120f, 560f, 170f, 0.3f, Color.white);
    }

    private static Action<ShapeBrush, float, float> Cascade()
    {
        var cut = new CascadeCut();
        Color green = new Color(0.62f, 0.86f, 0.3f);
        return (brush, width, t) =>
        {
            float left = -width * 0.5f;
            if (t < CascadeCut.Covered)
            {
                FakeMenu(brush, width, green, 10f, 0f);
            }
            else
            {
                FakeSelect(brush, width, green);
            }
            if (t >= 0f)
            {
                cut.Paint(brush, width, t, new Rect(left + 110f, 10f - 36f - 0f, 560f, 72f), 1, "TRAINING", green, true);
            }
        };
    }

    private static Action<ShapeBrush, float, float> Gust()
    {
        var cut = new GustCut();
        Color orange = new Color(1f, 0.58f, 0.3f);
        return (brush, width, t) =>
        {
            float x = GustCut.Front(width, t, 1);
            brush.Save();
            brush.ClipHalf(new Vector2(x, 0f), new Vector2(-1f, ScreenCuts.Slant));
            brush.Move(-200f * UiEase.InCubic(UiEase.Span(t, 0f, 0.3f)), 0f);
            FakeMenu(brush, width, Blue, 10f, 0f);
            brush.Restore();
            brush.Save();
            brush.ClipHalf(new Vector2(x, 0f), new Vector2(1f, -ScreenCuts.Slant));
            FakeMenu(brush, width, orange, t, 0.06f);
            brush.Restore();
            cut.Paint(brush, width, t, 1, orange);
        };
    }

    private static void Letters(ShapeBrush brush, float width, float time)
    {
        brush.Rect(0f, 0f, width, 1080f, new Color(0.03f, 0.05f, 0.12f));
        brush.Text("ABCDEFGHIJKLM", 0f, 260f, 110f, 0.5f, Color.white);
        brush.Text("NOPQRSTUVWXYZ", 0f, 100f, 110f, 0.5f, new Color(0.22f, 0.78f, 1f));
        brush.TextOutline("0123456789!?&", 0f, -60f, 110f, 0.5f, 4f, Color.white);
        brush.Save();
        brush.ClipHalf(new Vector2(0f, -200f), new Vector2(1f, 0.3f));
        brush.Text("ROLL! ROLL!", 0f, -260f, 150f, 0.5f, new Color(1f, 0.5f, 0.1f));
        brush.Restore();
        brush.Ring(new Vector2(600f, -300f), 90f, 12f, 4, 90f, Color.white);
        brush.Stripes(new Rect(-900f, -500f, 400f, 180f), 18f, 40f, 0.4f, time * 100f, Color.white);
        brush.Dots(new Rect(-300f, -500f, 500f, 180f), 30f, p => 12f * p.x, Color.white);
    }
}
