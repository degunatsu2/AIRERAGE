// 見本にできる場面の一覧（ゲームの中の、時刻だけから描く演出を、そのまま呼ぶ）。
using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Airerage.Runtime.Presentation.Vfx;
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
            case "praise":
                return Praise();
            case "ko":
                return Knockout();
            case "gate":
                return Gate();
            case "time":
                return TimeResult();
            case "pause":
                return Pause();
            case "dialog":
                return (b, width, t) =>
                {
                    b.Rect(0f, 0f, width + 20f, 1100f, new Color(0.5f, 0.62f, 0.8f));
                    b.Rect(0f, 0f, width + 20f, 1100f, new Color(0f, 0f, 0f, 0.72f * DialogAct.Dim(t)));
                    DialogAct.Paint(b, width, t, new Color(1f, 0.38f, 0.5f));
                    Vector2 open = DialogAct.Plate(t);
                    b.Slant(0f, 0f, 1060f * open.x, 360f * open.y, 0.12f, Color.white);
                };
            case "coin":
                return (b, width, t) =>
                {
                    FakeStage(b, width);
                    CoinAct.PaintPick(b, new Vector2(-420f, 60f), 42f, t, 1, 3);
                    CoinAct.PaintPick(b, new Vector2(-140f, 60f), 42f, t, 3, 4);
                    CoinAct.PaintPick(b, new Vector2(170f, 60f), 42f, t, 20, 5);
                    CoinAct.PaintPick(b, new Vector2(540f, 60f), 42f, t, 100, 6);
                };
            case "bank":
                return Bank(64, 9, 0);
            case "bankbig":
                return Bank(240, 4, 12);
            case "hit":
                return Hit(0.17f, 0.25f, new Vector2(1f, 0.35f));
            case "heavy":
                return Hit(0.34f, 1f, new Vector2(1f, 0.8f));
            case "parry":
                return Parry();
            case "appear":
                return Appear(new Color(1f, 0.55f, 0.2f), false, 58f);
            case "appearbank":
                return Appear(new Color(0.25f, 0.95f, 1f), false, 72f);
            case "appearjackpot":
                return Appear(new Color(1f, 0.85f, 0.3f), true, 48f);
            case "verdict":
                return Verdict("CLEAR!", new Color(0.4f, 1f, 0.5f), true);
            case "verdictfail":
                return Verdict("FAILED", new Color(1f, 0.35f, 0.32f), false);
            case "replay":
                return Replay("FINAL BLOW", new Color(1f, 0.45f, 0.3f), true, 1.1f);
            case "highlight":
                return Replay("HIGHLIGHT", new Color(0.35f, 0.85f, 1f), false, 1.3f);
            case "alert":
                return Alert(new AlertAct.Look { Title = "JACKPOT INCOMING", Accent = Color.white, Rainbow = true, Y = 216f, HitEvery = 0.29f, Hits = 6, Flash = 1f });
            case "point":
                return Alert(new AlertAct.Look { Title = "PLAYER 1 +1 POINT", Accent = new Color(1f, 0.8f, 0.3f), Y = 108f, Flash = 1f });
            case "cast":
                return Cast();
            case "respawn":
                return Respawn();
            case "result":
                return Result();
            case "finish":
                return Decision((act, b, w, t) => act.PaintFinish(b, w, t, 2f, "FINISH!", new Color(1f, 0.85f, 0.3f), false));
            case "wins":
                return Decision((act, b, w, t) => act.PaintFinish(b, w, t, 2f, "PLAYER 1 WINS!", new Color(1f, 0.45f, 0.3f), false));
            case "clear":
                return Decision((act, b, w, t) => act.PaintFinish(b, w, t, 2f, "CLEAR!", new Color(1f, 0.85f, 0.3f), true));
            case "overtime":
                return Decision((act, b, w, t) => act.PaintOvertime(b, w, t, 2f, new Color(1f, 0.6f, 0.15f), t * 2.1));
            case "smear":
                return Smear(Environment.GetEnvironmentVariable("SHAPE_LAB_SMEAR"));
            default:
                return Mocks.Create(name) ?? throw new ArgumentException($"場面がない: {name}");
        }
    }

    // 手足のオバケ（SmearShape）: 動きの道具（tools/characters/kit/motion.py）が書いた関節の位置から、絵 1 枚を 1/60 秒ずつ。
    // ファイルの view は、画面の真ん中に来る所（m）と、画面の高さ（m）。
    private static Action<ShapeBrush, float, float> Smear(string path)
    {
        JsonElement file = JsonDocument.Parse(File.ReadAllText(path)).RootElement;
        JsonElement cells = file.GetProperty("cells");
        JsonElement view = file.GetProperty("view");
        float unit = 1080f / view[2].GetSingle();
        var middle = new Vector2(view[0].GetSingle(), view[1].GetSingle());
        var skin = new SmearBand { From = 0.36f, To = 0.84f, Lit = Rgb(0xFFDCC5), Shade = Rgb(0xF0A98C), Line = Rgb(0x8A4A3C) };
        var sock = new SmearBand { From = 0.82f, To = 0.97f, Lit = Rgb(0xF7F8FC), Shade = Rgb(0xBCC6DE), Line = Rgb(0x5C6684) };
        var shoe = new SmearBand { From = 0.95f, To = 0f, Lit = Rgb(0xBDEB12), Shade = Rgb(0x7FB000), Line = Rgb(0x36500A) };
        var sleeve = new SmearBand { From = 0.30f, To = 1.14f, Lit = Rgb(0x14D8C6), Shade = Rgb(0x0E9AA0), Line = Rgb(0x0A4A56) };
        var hand = new SmearBand { From = 1.12f, To = 0f, Lit = skin.Lit, Shade = skin.Shade, Line = skin.Line };
        SmearBand[] leg = { skin, sock, shoe };
        SmearBand[] arm = { sleeve, hand };
        string[] names = { "L", "R", "LA", "RA" };
        var shape = new SmearShape();
        return (b, width, t) =>
        {
            int index = Math.Clamp((int)MathF.Round(t * 60f), 0, cells.GetArrayLength() - 1);
            JsonElement cell = cells[index];
            shape.Clear();
            foreach (JsonElement sweep in cell.GetProperty("sweep").EnumerateArray())
            {
                int limb = Array.IndexOf(names, sweep.GetProperty("limb").GetString());
                shape.Add(new SmearSweep
                {
                    Limb = (byte)limb, Kind = Enum.Parse<SmearKind>(sweep.GetProperty("kind").GetString(), true), Degrees = sweep.GetProperty("degrees").GetSingle(),
                    Gone = sweep.GetProperty("gone").GetSingle(), Reach = sweep.GetProperty("reach").GetSingle(), Seed = (byte)sweep.GetProperty("seed").GetInt32(),
                    Flat = sweep.GetProperty("flat").GetSingle(),
                }, Limb(cell, names[limb]), Limb(cells[Math.Max(0, index - 1)], names[limb]), limb < 2 ? leg : arm, new Color(1f, 1f, 1f), 0f);
            }
            b.Scale(unit);
            b.Move(-middle.x, -middle.y);
            for (int layer = 0; layer < 4; layer++)
            {
                for (int i = 0; i < shape.Triangles.Count; i += 3)
                {
                    int first = shape.Triangles[i];
                    if ((int)MathF.Round(-shape.Vertices[first].z / SmearShape.LayerGap) == layer)
                    {
                        Color32 c = shape.Colors[first];
                        b.Triangle(Pushed(shape, first), Pushed(shape, shape.Triangles[i + 1]), Pushed(shape, shape.Triangles[i + 2]), new Color(c.r / 255f, c.g / 255f, c.b / 255f));
                    }
                }
            }
        };
    }

    private static Vector2 Pushed(SmearShape shape, int i) => (Vector2)shape.Vertices[i] + shape.Push[i] * 0.007f;

    private static Color Rgb(int hex) => new Color(((hex >> 16) & 255) / 255f, ((hex >> 8) & 255) / 255f, (hex & 255) / 255f);

    private static SmearLimb Limb(JsonElement cell, string name)
    {
        JsonElement at = cell.GetProperty("limbs").GetProperty(name);
        Vector2 P(int i) => new Vector2(at[i][0].GetSingle(), at[i][1].GetSingle());
        return new SmearLimb { Root = P(0), Joint = P(1), End = P(2), Tip = P(3), Heel = P(4) };
    }

    // 一時停止: 0 秒で開き、0.8 秒で閉じる。
    private static Action<ShapeBrush, float, float> Pause()
    {
        var act = new PauseAct();
        return (b, width, t) =>
        {
            b.Rect(0f, 0f, width + 20f, 1100f, new Color(0.5f, 0.62f, 0.8f));
            b.Rect(0f, 0f, width + 20f, 1100f, new Color(0f, 0f, 0f, t < 0.8f ? 0.55f * PauseAct.Dim(t) : 0f));
            act.Paint(b, width, t, t < 0.8f ? -1f : t - 0.8f, new Color(0.35f, 0.85f, 1f));
        };
    }

    // タイムアタックの結果（自己ベストの更新）。行の文字は出さない。
    private static Action<ShapeBrush, float, float> TimeResult()
    {
        var act = new TimeResultAct();
        return (b, width, t) =>
        {
            b.Rect(0f, 0f, width + 20f, 1100f, new Color(0.5f, 0.62f, 0.8f));
            int ticks = (int)(6235 * TimeResultAct.Count(t));
            act.Paint(b, width, new TimeResultAct.Look
            {
                Time = t, Text = $"{ticks / 6000}:{ticks / 100 % 60:00}.{ticks % 100:00}", NewRecord = true, Color = new Color(1f, 0.85f, 0.3f), Flash = 1f,
            });
            for (int i = 0; i < 4; i++)
            {
                float y = TimeResultAct.RowY - i * TimeResultAct.RowStep;
                b.Slant(ResultAct.RowOffset(i, t) + TimeResultAct.Shift(y), y, 520f, 46f, ScreenCuts.Slant, new Color(1f, 1f, 1f, 0.12f));
            }
        };
    }

    // 試合へ入るゲート: 0 秒で閉じ始め、1 秒で開き始める。
    private static Action<ShapeBrush, float, float> Gate()
    {
        var act = new GateAct();
        var accent = new Color(1f, 0.45f, 0.2f);
        return (b, width, t) =>
        {
            b.Rect(0f, 0f, width + 20f, 1100f, t < 0.8f ? new Color(0.86f, 0.9f, 0.95f) : new Color(0.24f, 0.42f, 0.74f));
            if (t - 1f < GateAct.OpenSeconds)
            {
                act.Paint(b, width, new GateAct.Look
                {
                    Close = t, Open = t - 1f, Time = t, Name = "LAVA CORE", Accent = accent,
                    Door = Color.Lerp(new Color(0.05f, 0.06f, 0.09f), accent, 0.22f), Flash = 1f,
                });
            }
        };
    }

    // キャラクター選択: 0 秒でカーソルが移り、1.2 秒で決める。左の白い背景と、モデルの場所の目印つき。
    // 命中（左の人が右の人を打つ。ヒットストップの後に、右の人が飛んでいく）。
    private static Action<ShapeBrush, float, float> Hit(float hold, float power, Vector2 way)
    {
        return (b, width, t) =>
        {
            FakeStage(b, width);
            float s = Mathf.Max(0f, t - hold);
            var victim = new Vector2(60f, -60f) + way * (1100f * s * Mathf.Exp(-1.5f * s));
            b.Rect(-40f, -60f, 34f, 74f, new Color(1f, 0.45f, 0.28f));
            b.Rect(victim.x, victim.y, 34f, 74f, new Color(0.25f, 0.72f, 1f));
            HitAct.Paint(b, new Vector2(48f, -50f), 42f, t, hold, way, power, 5, new Color(1f, 0.45f, 0.28f));
        };
    }

    private static Action<ShapeBrush, float, float> Parry()
    {
        return (b, width, t) =>
        {
            FakeStage(b, width);
            b.Rect(-60f, -60f, 34f, 74f, new Color(1f, 0.45f, 0.28f));
            b.Rect(60f, -60f, 34f, 74f, new Color(0.25f, 0.72f, 1f));
            HitAct.PaintParry(b, new Vector2(38f, -50f), 42f, t, new Vector2(-1f, 0f), 5, new Color(0.25f, 0.72f, 1f));
        };
    }

    // 拠点で確定（左下の人が輪に触れた）。
    private static Action<ShapeBrush, float, float> Bank(int amount, int seed, int chain)
    {
        var act = new CoinAct();
        return (b, width, t) =>
        {
            FakeStage(b, width);
            var ring = new Vector2(120f, 40f);
            if (t < CoinAct.Bank)
            {
                b.Ring(ring, 72f, 5f, 32, 0f, new Color(1f, 0.8f, 0.22f));
            }
            b.Rect(60f, -20f, 34f, 74f, new Color(0.25f, 0.72f, 1f));
            act.PaintBank(b, width, new Vector2(60f, -20f), ring, 72f, 42f, t, amount, seed, new Color(0.25f, 0.72f, 1f), chain, chain, new Color(1f, 0.55f, 0.2f));
        };
    }

    // 大事な物が現れる瞬間（左は、前の場所からなくなるとき）。
    private static Action<ShapeBrush, float, float> Appear(Color color, bool rainbow, float radius)
    {
        var act = new AppearAct();
        return (b, width, t) =>
        {
            FakeStage(b, width);
            var at = new Vector2(120f, 40f);
            if (t > 0f)
            {
                float pop = UiEase.Spring(UiEase.Span(t, 0f, 0.5f), 2.2f, 5f);
                b.Regular(at, radius * 0.62f * pop, 24, 0f, color);
                b.Regular(at, radius * 0.4f * pop, 24, 0f, new Color(1f, 0.95f, 0.7f));
            }
            act.Paint(b, at, radius, t, 11, color, rainbow, 1f);
            var old = new Vector2(-520f, -40f);
            if (t < 0f)
            {
                b.Ring(old, radius, radius * 0.1f, 32, 0f, color);
            }
            act.PaintLeave(b, old, radius, t, color);
        };
    }

    // 自分のミッションの結果。
    private static Action<ShapeBrush, float, float> Verdict(string text, Color color, bool clear)
    {
        var act = new VerdictAct();
        return (b, width, t) =>
        {
            FakeStage(b, width);
            act.Paint(b, width, t, 1.1f, new VerdictAct.Look { Text = text, Color = color, Clear = clear, Flash = 1f });
        };
    }

    // 試合の後のリプレイの枠（impact 秒が決め手の瞬間）。
    private static Action<ShapeBrush, float, float> Replay(string title, Color color, bool slow, float impact)
    {
        var act = new ReplayAct();
        return (b, width, t) =>
        {
            FakeStage(b, width);
            act.Paint(b, width, new ReplayAct.Look
            {
                Title = title, Color = color, Time = t, Since = t >= impact ? t - impact : -1f, Progress = t / 2.5f, Slow = slow, Flash = 1f,
            });
        };
    }

    // 試合の途中の知らせの帯。
    private static Action<ShapeBrush, float, float> Alert(AlertAct.Look look)
    {
        var act = new AlertAct();
        return (b, width, t) =>
        {
            FakeStage(b, width);
            act.Paint(b, width, t, 2.6f, look);
        };
    }

    private static Action<ShapeBrush, float, float> Cast()
    {
        var act = new CastAct();
        return (b, width, t) =>
        {
            b.Rect(0f, 0f, width + 20f, 1100f, new Color(0.24f, 0.42f, 0.74f));
            b.Rect(0f, -430f, width + 20f, 260f, new Color(0.1f, 0.14f, 0.24f));
            act.Paint(b, width, new CastAct.Look
            {
                Name = "STORM RUNNER", Before = "SPACE TRAVELER", Color = new Color(0.65f, 1f, 0f), ColorBefore = new Color(0.6f, 0.3f, 1f),
                Since = t + 0.05f, Decide = t - 1.2f, Time = t + 10f, Flash = 1f,
            });
            b.Quad(new Vector2(-980f, 560f), new Vector2(-90f, 560f), new Vector2(-430f, -560f), new Vector2(-980f, -560f), new Color(0.86f, 0.96f, 0.74f));
            b.Rect(88f, -120f, 150f, 620f, new Color(0.2f, 0.25f, 0.3f));
        };
    }

    // 復帰: 1 人用のカメラの大きさ（1m が 60）と、ステージ全体のカメラの大きさ（1m が 20）。
    private static Action<ShapeBrush, float, float> Respawn()
    {
        var act = new RespawnAct();
        return (b, width, t) =>
        {
            b.Rect(0f, 0f, width + 20f, 1100f, new Color(0.36f, 0.5f, 0.68f));
            foreach (float x in new[] { -380f, 420f })
            {
                float m = x < 0f ? 60f : 20f;
                if (t >= RespawnAct.Land)
                {
                    b.Rect(x, 0f, m, m * 2f, new Color(0.9f, 0.6f, 0.2f));
                }
                act.Paint(b, new Vector2(x, 0f), m, t, 3, new Color(1f, 0.55f, 0.2f));
            }
        };
    }

    // 結果: 後ろの絵（ResultAct）と、ゲームでは OnGUI で描く札の代わりの形。2.2 秒でページをめくる。
    private static Action<ShapeBrush, float, float> Result()
    {
        var act = new ResultAct();
        var hero = new Rect(140f, 108f, 780f, 748f);
        var rows = new[] { new Rect(1130f, 230f, 640f, 144f), new Rect(1130f, 418f, 640f, 144f), new Rect(1130f, 606f, 640f, 144f) };
        var colors = new[] { new Color(1f, 0.82f, 0.25f), new Color(0.62f, 0.95f, 0.25f), new Color(0.25f, 0.9f, 0.45f) };
        var red = new Color(1f, 0.3f, 0.27f);
        return (b, width, t) =>
        {
            float page = t < 2.2f ? t : t - 2.2f;
            // 試合の画面の代わりの灰色と、暗くする面。
            b.Rect(0f, 0f, width + 20f, 1100f, t < ResultAct.Covered ? new Color(0.45f, 0.55f, 0.66f) : new Color(0.13f, 0.16f, 0.2f));
            act.Paint(b, width, new ResultAct.Look
            {
                Time = t, PageTime = page, Page = t < 2.2f ? 0 : 1, PageStep = 1, Color = red, Wall = "WINNER", Hero = hero, Rows = rows,
            });
            act.PaintHeading(b, width, t, "RESULT", 110f, 74f, 38f, new Color(1f, 0.85f, 0.3f));
            if (t >= 2.2f)
            {
                return;
            }
            for (int i = 0; i < rows.Length; i++)
            {
                float x = rows[i].center.x - 960f + ResultAct.RowOffset(i, t);
                float y = 540f - rows[i].center.y;
                b.Slant(x - 12f, y - 12f, rows[i].width, rows[i].height, 0.13f, colors[i]);
                b.Slant(x, y, rows[i].width, rows[i].height, 0.13f, new Color(0.04f, 0.06f, 0.1f));
                b.Text("PLAYER" + (i + 2), x - 200f, y + 20f, 24f, 0f, Color.white);
            }
            float scale = ResultAct.HeroScale(t);
            if (scale > 0f)
            {
                b.Save();
                b.Move(hero.center.x - 960f, 540f - hero.center.y);
                b.Scale(scale);
                b.Alpha *= ResultAct.HeroAlpha(t);
                b.Slant(-14f, -12f, hero.width, hero.height, 0.1f, red);
                b.Slant(0f, 0f, hero.width, hero.height, 0.1f, new Color(0.12f, 0.05f, 0.07f));
                b.Text("PLAYER1", 0f, -110f, 40f, 0.5f, Color.white);
                b.Text("132", 0f, -230f, 62f, 0.5f, new Color(1f, 0.85f, 0.2f));
                b.Restore();
            }
        };
    }

    // タイトル: 前奏の演出 → 窓が開いて、帯・ロゴ・案内（TitleStage と TitleLogo と同じ順に重ねる）。
    private static Action<ShapeBrush, float, float> Title()
    {
        var opening = new TitleOpening();
        var idle = new TitleIdle();
        TitleLogoPainter logo = null;
        return (brush, width, t) =>
        {
            logo ??= new TitleLogoPainter(brush);
            FakeStage(brush, width);
            TitleOpening.Placement at = Logo;
            idle.Paint(brush, width, (t - TitleOpening.BandAt) * 2f, (t - TitleOpening.PromptAt) * 2f, t * 2f, at.Center.y, 440f);
            opening.Paint(brush, width, t, at, true);
            if (t >= TitleOpening.HandOffAt)
            {
                brush.Save();
                brush.Move(at.Center);
                brush.Scale(at.Scale, -at.Scale);
                brush.Move(-TitleLogoShape.Bounds.center);
                logo.Paint(TitleLogoTimeline.ConnectAt + t - TitleOpening.ConnectAt, t * 2f, Color.white, new Color(0.22f, 0.784f, 1f));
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
            act.Paint(brush, width, new Vector2(-420f, 160f), t, "CASTLE IN THE AIR", new Color(0.15f, 0.85f, 0.8f), 0.72f, 3);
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
            PaintCombo(act, brush, width, count, t, (count - 2) * Step, 10f * Step + 0.4f, 340f);
        };
    }

    // 褒め言葉の 5 段階（2・5・8・12・18 コンボ）を、3 秒ごとに。
    private static Action<ShapeBrush, float, float> Praise()
    {
        var act = new ComboAct();
        int[] counts = { 2, 5, 8, 12, 18 };
        return (brush, width, t) =>
        {
            FakeStage(brush, width);
            int i = Mathf.Min(counts.Length - 1, Mathf.FloorToInt(t / 3f));
            float s = t - i * 3f;
            PaintCombo(act, brush, width, counts[i], s + 1f, 1f, 1.1f, 240f);
        };
    }

    private static void PaintCombo(ComboAct act, ShapeBrush brush, float width, int count, float t, float at, float ended, float y)
    {
        var look = new ComboAct.Look
        {
            Left = -width * 0.5f,
            Y = y,
            Count = count,
            Coins = Mathf.Lerp((count - 1) * 7f, count * 7f, UiEase.Expo((t - at) / 0.2f)),
            Hitstun = t < ended ? Mathf.Clamp01(1f - (t - at) / 0.45f) : 0f,
            Age = t - at,
            Born = t,
            Ended = t - ended,
            Linger = PraiseAct.Hold(PraiseAct.StageOf(count)),
            Alpha = 1f,
        };
        act.Paint(brush, look);
        act.PaintPraise(brush, look);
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
            cut.PaintSheet(brush, width, t, left + width * 0.21f, left + width * 0.42f, Blue);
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
