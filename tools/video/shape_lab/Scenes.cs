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
            case "round":
                return Round();
            case "intro":
                return (b, w, t) =>
                {
                    FakeStage(b, w);
                    IntroAct.Paint(b, w, t, 0.4f, "SKYLINE NIGHT", new Color(1f, 0.35f, 0.75f), 1f);
                };
            case "super":
                return Super();
            case "combo":
                return Combo();
            case "ko":
                return Knockout();
            case "finish":
                return Decision((act, b, w, t) => act.PaintFinish(b, w, t, 2f, "FINISH!", new Color(1f, 0.85f, 0.3f), false));
            case "wins":
                return Decision((act, b, w, t) => act.PaintFinish(b, w, t, 2f, "PLAYER 1 WINS!", new Color(1f, 0.45f, 0.3f), false));
            case "clear":
                return Decision((act, b, w, t) => act.PaintFinish(b, w, t, 2f, "CLEAR!", new Color(1f, 0.85f, 0.3f), true));
            case "overtime":
                return Decision((act, b, w, t) => act.PaintOvertime(b, w, t, 2f, new Color(1f, 0.6f, 0.15f), t * 2.1));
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

    // ---- 試合の中（後ろは、足場だけの仮の絵） ----

    private static void FakeStage(ShapeBrush b, float width)
    {
        b.Quad(new Vector2(-width, -540f), new Vector2(width, -540f), new Vector2(width, 540f), new Vector2(-width, 540f), new Color(0.62f, 0.74f, 0.86f), new Color(0.62f, 0.74f, 0.86f), new Color(0.33f, 0.52f, 0.78f), new Color(0.33f, 0.52f, 0.78f));
        foreach (Rect box in new[] { new Rect(0f, -330f, 900f, 90f), new Rect(-620f, -120f, 330f, 40f), new Rect(600f, -60f, 330f, 40f), new Rect(0f, 120f, 260f, 34f), new Rect(-420f, 260f, 200f, 30f) })
        {
            b.Rect(box.x, box.y, box.width, box.height, new Color(0.24f, 0.3f, 0.4f));
            b.Rect(box.x, box.y + box.height * 0.5f, box.width, 8f, new Color(0.95f, 0.98f, 1f));
        }
        b.Rect(-150f, -245f, 44f, 80f, new Color(1f, 0.45f, 0.3f));
        b.Rect(180f, -245f, 44f, 80f, new Color(0.3f, 0.75f, 1f));
    }

    // 始まりの合図（時刻 0 が ROLL!。1 拍 0.4615 秒 = 130 BPM。4 拍前と 2 拍前）。
    private static Action<ShapeBrush, float, float> Round()
    {
        var act = new RoundCallAct { Accent = new Color(0.2f, 0.78f, 1f) };
        return (brush, width, t) =>
        {
            FakeStage(brush, width);
            act.Paint(brush, width, -t, 1.846f, 0.923f);
        };
    }

    // 左上の人が 0 秒、右下の人が 1 秒に出す。
    private static Action<ShapeBrush, float, float> Super()
    {
        var act = new SuperAct();
        return (brush, width, t) =>
        {
            FakeStage(brush, width);
            act.Paint(brush, width, new Vector2(-420f, 160f), t, "TAILWIND", new Color(0.15f, 0.85f, 0.8f), 0.72f, 3);
            act.Paint(brush, width, new Vector2(380f, -190f), t - 1f, "COSMIC RAY", new Color(0.62f, 0.5f, 1f), 0.72f, 5);
        };
    }

    // 0.3 秒ごとに 1 つ増え、12 で終わる。
    private static Action<ShapeBrush, float, float> Combo()
    {
        var act = new ComboAct();
        return (brush, width, t) =>
        {
            FakeStage(brush, width);
            const float Step = 0.3f;
            int count = Mathf.Min(12, 2 + Mathf.FloorToInt(t / Step));
            float at = (count - 2) * Step;
            float ended = 10f * Step + 0.4f;
            act.Paint(brush, new ComboAct.Look
            {
                Left = -width * 0.5f,
                Y = 340f,
                Count = count,
                Coins = Mathf.Lerp((count - 1) * 7f, count * 7f, UiEase.Expo((t - at) / 0.2f)),
                Hitstun = t < ended ? Mathf.Clamp01(1f - (t - at) / 0.45f) : 0f,
                Age = t - at,
                Born = t,
                Ended = t - ended,
                Linger = 1.2f,
                Alpha = 1f,
            });
        };
    }

    // 右の端・左上の角・下の端で、1 秒ごとに。
    private static Action<ShapeBrush, float, float> Knockout()
    {
        var act = new KnockoutAct();
        return (brush, width, t) =>
        {
            FakeStage(brush, width);
            act.Paint(brush, width, new Vector2(width * 0.5f, 120f), new Vector2(-1f, -0.1f), t, 3, new Color(1f, 0.45f, 0.3f), true);
            act.Paint(brush, width, new Vector2(-width * 0.5f, 380f), new Vector2(1f, -0.5f), t - 1f, 8, new Color(0.3f, 0.75f, 1f), true);
            act.Paint(brush, width, new Vector2(-250f, -540f), new Vector2(0.1f, 1f), t - 2f, 12, new Color(0.5f, 0.9f, 0.35f), false);
        };
    }

    private static Action<ShapeBrush, float, float> Decision(Action<DecisionAct, ShapeBrush, float, float> paint)
    {
        var act = new DecisionAct();
        return (brush, width, t) =>
        {
            FakeStage(brush, width);
            paint(act, brush, width, t);
        };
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
