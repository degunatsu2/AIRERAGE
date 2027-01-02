// 画面の部品（Skin）で組んだ、画面の見本（配置と色の強さを決めるため。日本語の字と写真・3D は出ないので、四角と影絵で代える）。
using System;
using Airerage.Runtime.UI;
using Airerage.Runtime.UI.Shapes;
using UnityEngine;

public static class Mocks
{
    private static readonly string[] Items = { "SINGLE", "LOCAL", "NETWORK", "TRAINING", "OPTIONS", "QUIT" };
    private static readonly Color[] Accents =
    {
        new Color(0.38f, 0.62f, 1f), new Color(1f, 0.58f, 0.3f), new Color(0.2f, 0.86f, 0.78f), new Color(0.62f, 0.86f, 0.3f), new Color(0.68f, 0.56f, 1f), new Color(1f, 0.38f, 0.5f),
    };

    public static Action<ShapeBrush, float, float> Create(string name)
    {
        string[] parts = name.Split('_');
        int index = parts.Length > 1 ? int.Parse(parts[1]) : 0;
        switch (parts[0])
        {
            case "menu":
                return (b, w, t) => Menu(b, w, t, index);
            case "stages":
                return (b, w, t) => Stages(b, w, t, index);
            case "options":
                return (b, w, t) => Options(b, w, t, index);
            case "hud":
                return (b, w, t) => Hud(b, w, t, index);
            case "plates":
                return (b, w, t) => Plates(b, w, t);
            case "skills":
                return (b, w, t) => Skills(b, w, t);
            case "guides":
                return (b, w, t) => Guides(b, w, t);
            case "heads":
                return (b, w, t) => Heads(b, w, t);
            case "small":
                return (b, w, t) => Small(b, w, t);
            case "lesson":
                return (b, w, t) => Lesson(b, w, t);
            case "bands":
                return (b, w, t) => Bands(b, w, t, index);
            case "result":
                return (b, w, t) => Result(b, w, t);
            case "toast":
                return (b, w, t) => Toasts(b, w, t);
            case "board":
                return (b, w, t) => Board(b, w, t, index);
            case "call":
                return (b, w, t) => Call(b, w, t);
            case "wanted":
                return (b, w, t) => Wanted(b, w, t);
            case "gauge":
                return (b, w, t) => Gauges(b, w, t);
            case "charge":
                return (b, w, t) => Charge(b, w, t);
            default:
                return null;
        }
    }

    // 大事な告知の「呼び出し」（docs/15 6.86）。画面の上の真ん中のタイマーの右に、3 枚が続けて出る。
    private static void Call(ShapeBrush b, float width, float t)
    {
        Stage(b, width);
        var rows = new (float at, string title, int seconds, Color color, bool rainbow)[]
        {
            (0.2f, "BANK MOVES", 10, new Color(0.31f, 0.84f, 1f), false), (2.0f, "HOT AREA", 10, new Color(1f, 0.55f, 0.15f), false), (3.8f, "JACKPOT", 10, Color.white, true),
        };
        const float lean = 0.3f;
        const float w = 260f;
        float y = 540f - 4f;
        for (int i = rows.Length - 1; i >= 0; i--)
        {
            float age = t - rows[i].at;
            if (age <= 0f)
            {
                continue;
            }
            float grow = NoticeCall.Grow(age);
            float high = NoticeBlade.Height * grow;
            float left = 120f;
            float shown = UiEase.Expo(UiEase.Clamp01(age / 0.3f));
            b.Save();
            b.Move(left + w * grow * 0.5f, y - high * 0.5f);
            b.Scale(grow);
            b.ClipHalf(new Vector2(-w * 0.5f, 0f), new Vector2(1f, 0f));
            NoticeCall.Whip(b, w, lean, age, rows[i].rainbow ? Skin.Gold : rows[i].color);
            b.Save();
            b.Move(-w * (1f - shown), 0f);
            NoticeBlade.Paint(b, w, lean, true, rows[i].color, rows[i].rainbow, t, 0f);
            b.Text(rows[i].title, NoticeBlade.LeftAt(w, lean) + 14f, NoticeBlade.Middle - 6f, 12f, 0f, Color.white, 0.04f);
            Vector2 at = NoticeBlade.SecondsAt(w, lean);
            string seconds = (rows[i].seconds - (int)age).ToString();
            b.Text(seconds, at.x, at.y - 8.5f, 17f, 0.5f, Skin.Ink);
            NoticeCall.Cover(b, w, lean, age, rows[i].title, seconds, rows[i].color, rows[i].rainbow, t, 1f);
            b.Restore();
            b.Restore();
            y -= (high + 4f) * UiEase.Clamp01(age / 0.15f);
        }
        b.Slant(0f, 540f - 40f, 230f, 80f, 0f, Skin.Ink);
        b.Text("1:32", 0f, 540f - 64f, 38f, 0.5f, Color.white);
    }

    // 円形ゲージ（docs/15 6.86）。左の大きいのは絵の確認、右は試合の大きさ（1m = 55）。
    private static readonly float[][] GaugeLit = new float[6][];
    private static readonly float[][] GaugeGone = new float[6][];

    private static void Gauges(ShapeBrush b, float width, float t)
    {
        Stage(b, width);
        var rows = new (float x, float y, float metre, float radius, float w, float seconds, bool up, Color color)[]
        {
            (-520f, 60f, 230f, 1.3f, 0.18f, 3f, false, new Color(0.65f, 0.3f, 1f)), (60f, 60f, 230f, 0.85f, 0.14f, 2f, true, Skin.Gold),
            (420f, 300f, 55f, 1.3f, 0.18f, 3f, false, new Color(0.65f, 0.3f, 1f)), (420f, 300f, 55f, 1.8f, 0.16f, 2.4f, false, new Color(0.3f, 0.85f, 1f)),
            (700f, 300f, 55f, 2.45f, 0.18f, 3f, false, new Color(0.45f, 1f, 0.6f)), (560f, -60f, 55f, 0.5f, 0.08f, 2f, false, new Color(1f, 0.6f, 0.2f)),
        };
        for (int k = 0; k < rows.Length; k++)
        {
            var r = rows[k];
            GaugeLit[k] ??= new float[RingBlade.Segments];
            GaugeGone[k] ??= new float[RingBlade.Segments];
            float part = UiEase.Clamp01(t / r.seconds);
            float value = r.up ? part : 1f - part;
            for (int i = 0; i < RingBlade.Segments; i++)
            {
                float edge = i / (float)RingBlade.Segments * r.seconds;
                GaugeLit[k][i] = r.up && t >= edge ? t - edge : 1000f;
                float gone = r.seconds - edge;
                GaugeGone[k][i] = !r.up && t >= gone ? t - gone : -1f;
            }
            b.Save();
            b.Move(r.x, r.y);
            b.Scale(r.metre);
            b.Rect(0f, 0f, 0.7f, 1.8f, new Color(0.9f, 0.75f, 0.6f));
            if (part < 1f)
            {
                RingBlade.Paint(b, new RingBlade.Look { Radius = r.radius, Width = r.w, Fraction = value, Color = r.color, Countdown = !r.up, Age = t, Flash = 1f, SinceLit = r.up ? GaugeLit[k] : null, SinceGone = r.up ? null : GaugeGone[k] });
            }
            else
            {
                RingBlade.PaintBurst(b, r.radius, r.w, t - r.seconds, r.color);
            }
            b.Restore();
        }
    }

    // ためる技（docs/15 6.86）。左は大きく、右は試合の大きさ。0.45 秒ごとに段階が上がり、最後に当たる。
    private static readonly Color[] ChargeColors = { Color.white, new Color(0.3f, 1f, 0.35f), new Color(0.25f, 0.55f, 1f), new Color(0.72f, 0.3f, 1f), new Color(1f, 0.8f, 0.15f) };

    private static void Charge(ShapeBrush b, float width, float t)
    {
        Stage(b, width);
        const float step = 0.45f;
        const int levels = 6;
        var act = new ChargeAct(k => ChargeColors[Math.Min(k, ChargeColors.Length - 1)]);
        int level = Math.Min(levels - 1, (int)(t / step));
        float hold = step * (levels + 0.6f);
        for (int k = 0; k < 2; k++)
        {
            b.Save();
            b.Move(k == 0 ? -420f : 520f, 0f);
            b.Scale(k == 0 ? 170f : 55f);
            var look = new ChargeAct.Look
            {
                Level = level, Levels = levels, Color = ChargeColors[Math.Min(level, 4)], Rainbow = level == levels - 1, Charging = t < hold, Facing = 1, Reach = 1.5f,
                Age = t, SinceRise = level > 0 ? t - level * step : 1000f, Seed = 3,
            };
            if (t < hold + 0.35f)
            {
                act.Paint(b, look);
            }
            act.PaintHit(b, new Vector2(1.6f, 0f), level, levels, t - hold - 0.1f, 1, look.Color, look.Rainbow, 3);
            b.Rect(0f, 0f, 0.62f, 1.8f, new Color(0.9f, 0.75f, 0.6f));
            b.Restore();
        }
    }

    // WANTED の手配書（docs/15 6.86）。右上の札の左へ出て、札に収まる。
    private static void Wanted(ShapeBrush b, float width, float t)
    {
        Stage(b, width);
        float right = width * 0.5f - 16f - PlayerBlade.Width * 0.5f;
        float y = 540f - 120f;
        b.Save();
        b.Move(right, y);
        PlayerBlade.PaintPlate(b, new PlayerBlade.Face { Rank = 1, Scored = true, Color = Players[2], Bank = "120", Coins = "112", Kills = "3", Falls = "1" });
        float s = t - 0.2f;
        float stamp = UiEase.Clamp01((s - WantedAct.Seconds) / 0.6f);
        if (stamp > 0f)
        {
            PlayerBlade.Poster(b, false, UiEase.Clamp01(stamp / 0.35f), UiEase.Clamp01((stamp - 0.35f) / 0.65f), 0f);
            PlayerBlade.Stamp(b, UiEase.Clamp01(stamp / 0.35f), UiEase.Clamp01((stamp - 0.35f) / 0.65f), 1f - UiEase.Clamp01((s - WantedAct.Seconds - 1f) / 0.5f), 1f);
        }
        b.Restore();
        if (s > 0f && s < WantedAct.Seconds)
        {
            b.Save();
            var home = new Vector2(right - PlayerBlade.Width * 0.5f - 40f - WantedAct.Width * 0.5f, y - 30f);
            b.Move(home);
            Rect logo = PlayerBlade.Of(false).Logo;
            var to = new Vector2(right + PlayerBlade.X(logo.center.x), y + PlayerBlade.Y(logo.center.y)) - home;
            WantedAct.Paint(b, s, to, 112, "PLAYER 3", 1f);
            b.Restore();
        }
    }

    // 頭上の番号の札・所持コイン・連鎖（docs/15 6.84）。左は 3 倍、右は実寸。
    private static void Heads(ShapeBrush b, float width, float t)
    {
        Stage(b, width);
        for (int k = 0; k < 2; k++)
        {
            for (int i = 0; i < 4; i++)
            {
                b.Save();
                b.Move(k == 0 ? -640f : 560f, 340f - i * 240f);
                b.Scale(k == 0 ? 3f : 1f);
                string name = new[] { "P1", "CPU2", "P3", "CPU4" }[i];
                const float h = 26f;
                float w = ShapeBrush.Width(name, h * HeadBlade.Letter, 0.03f) + 24f + h * HeadBlade.Lean;
                HeadBlade.Tag(b, w, h, Players[i]);
                b.Text(name, 0f, -h * HeadBlade.Letter * 0.5f, h * HeadBlade.Letter, 0.5f, Skin.On(Players[i]), 0.03f);
                float x = w * 0.5f + 14f;
                HeadBlade.Coin(b, x, 0f, 17f);
                string held = new[] { "50", "7", "165", "18" }[i];
                HeadBlade.Word(b, held, x + 14f, -7f, 14f, 0f, Color.white);
                if (i == 1)
                {
                    HeadBlade.Word(b, "+20", x + 14f + ShapeBrush.Width(held, 14f, 0.02f) + 9f, -9f, 18f, 0f, Skin.Gold);
                }
                if (i != 3)
                {
                    b.Move(0f, h * 0.5f + 4f);
                    HeadBlade.Chain(b, (2 + i * 3).ToString(), 12f, i == 0 ? 1.3f : 1f, 0.7f - i * 0.2f, i == 0 ? Color.white : Color.Lerp(Skin.Gold, new Color(1f, 0.35f, 0.3f), i * 0.45f), Color.Lerp(Skin.Gold, new Color(1f, 0.35f, 0.3f), i * 0.45f));
                }
                b.Restore();
            }
        }
    }

    // 画面の外の物を指す札（docs/15 6.84）。
    private static void Guides(ShapeBrush b, float width, float t)
    {
        Stage(b, width);
        var blue = new Color(0.35f, 0.85f, 1f);
        var rows = new (GuideMark mark, Color color, string title, string sub, string accent, int seconds, bool rainbow)[]
        {
            (GuideMark.Bank, blue, "BANK", "42m", ">2ND", -1, false), (GuideMark.Bank, blue, "NEXT", null, null, 8, false), (GuideMark.Fruit, new Color(1f, 0.45f, 0.35f), "HOT AREA", null, null, 12, false),
            (GuideMark.Jackpot, Color.white, "JACKPOT", null, null, -1, true), (GuideMark.Pile, Skin.Gold, "COIN 61", null, null, -1, false), (GuideMark.Coin, Skin.Gold, "COIN", "12m", null, -1, false),
            (GuideMark.Person, Players[0], "PLAYER 1", null, null, -1, false), (GuideMark.Person, Players[1], "PLAYER 2", null, null, -1, false), (GuideMark.Poster, Players[2], "PLAYER 3", null, null, -1, false),
            (GuideMark.Star, blue, "ANCHOR", null, null, -1, false),
        };
        for (int i = 0; i < rows.Length; i++)
        {
            var row = rows[i];
            b.Save();
            b.Move(-560f + i % 3 * 500f, 380f - i / 3 * 210f);
            b.Scale(2f);
            GuideBlade.Paint(b, row.mark, row.color, row.rainbow, t);
            if (row.seconds >= 0)
            {
                b.Text(row.title, GuideBlade.TextCenter(13f), 8.5f, 9f, 0.5f, Color.Lerp(row.color, Color.white, 0.55f), 0.03f);
                b.Text(row.seconds.ToString(), GuideBlade.TextCenter(-8f), -18f, 21f, 0.5f, Color.white);
            }
            else if (row.sub != null)
            {
                b.Text(row.title, GuideBlade.TextCenter(10f), 3.5f, 12.5f, 0.5f, Color.white, 0.03f);
                b.Text(row.sub + (row.accent != null ? "  " + row.accent : ""), GuideBlade.TextCenter(-11f), -16f, 10.5f, 0.5f, row.accent != null ? new Color(0.36f, 1f, 0.55f) : Color.white, 0.02f);
            }
            else
            {
                b.Text(row.title, GuideBlade.TextCenter(0f), -6.5f, Mathf.Min(13f, GuideBlade.TextWidth / ShapeBrush.Width(row.title, 1f, 0.03f)), 0.5f, Color.white, 0.03f);
            }
            if (i == 2)
            {
                GuideBlade.Veil(b, new Color(1f, 1f, 1f, 0.6f * Mathf.Clamp01(1f - t * 2f)));
                GuideBlade.Ripple(b, row.color, Mathf.Clamp01(t), 1f);
            }
            GuideBlade.Pointer(b, new Vector2(i % 3 == 0 ? -112f : i % 3 == 1 ? 0f : 112f, i % 3 == 1 ? -46f : 0f), 30f, i % 3 == 0 ? 180f : i % 3 == 1 ? -90f : 0f, row.rainbow ? Color.HSVToRGB(Mathf.Repeat(t, 1f), 0.6f, 1f) : row.color);
            b.Restore();
        }
        for (int i = 0; i < 4; i++)
        {
            b.Save();
            b.Move(-700f + i * 230f, -430f);
            GuideBlade.Paint(b, rows[i * 2].mark, rows[i * 2].color, rows[i * 2].rainbow, t);
            b.Text(rows[i * 2].title, GuideBlade.TextCenter(0f), -6.5f, Mathf.Min(13f, GuideBlade.TextWidth / ShapeBrush.Width(rows[i * 2].title, 1f, 0.03f)), 0.5f, Color.white, 0.03f);
            b.Restore();
        }
    }

    // 画面の下の技の札（docs/15 6.84）。t は、右の列の「使えるようになった・使った」からの秒。
    private static void Skills(ShapeBrush b, float width, float t)
    {
        Stage(b, width);
        SkillBlade.Face Special(string text, string label, float fill, bool ready, int charges = 1, float stacks = 0f, bool use = false) => new SkillBlade.Face
        {
            Text = text, Label = label, Fill = fill, Ready = ready, InUse = use, MaxCharges = charges, Stacks = stacks, Line = -1f, HeistFive = -1f, HeistTen = -1f, Key = "Q",
        };
        SkillBlade.Face Super(string text, string label, float fill, bool ready, float line, float five = -1f, float ten = -1f) => new SkillBlade.Face
        {
            IsSuper = true, Text = text, Label = label, Fill = fill, Ready = ready, MaxCharges = 1, Line = line, HeistFive = five, HeistTen = ten, Key = "R",
        };
        var rows = new[]
        {
            new[] { Special("WHIRLWIND", "", 1f, true), Special("3.4", "GUST", 0.62f, false), Super("64.3%", "STORM DASH", 0.643f, false, 1f) },
            new[] { Special("SKY ROCKET", "", 1f, true), Special("PORTAL", "x2", 1f, true, 2, 2f), Super("100.0%", "READY!", 1f, true, 1f) },
            new[] { Special("AIM", "TALENT SNATCH", 0.5f, false, 1, 0f), Special("PORTAL", "x1  4.5", 0.4f, true, 2, 1.4f), Super("82.0%", "READY!", 0.82f, true, 0.7f) },
            new[] { Special("TALENT SNATCH", "STOLEN", 1f, true), Special("ACTIVE", "SAFE", 1f, false), Super("+30", "HEIST 3.2s", 0.4f, false, 1f, 0.64f, 0.32f) },
            new[] { Special("MISDIRECTION", "", 1f, true), Special("INAZUMA STEP", "", 1f, false, 1, 0f, true), Super("12.0%", "BALL LIGHTNING", 0.12f, false, 0.7f) },
        };
        for (int column = 0; column < 2; column++)
        {
            for (int i = 0; i < rows.Length; i++)
            {
                b.Save();
                b.Move(-470f + column * 960f, 380f - i * 180f);
                b.Scale(1.7f);
                for (int slot = 0; slot < 3; slot++)
                {
                    b.Save();
                    b.Move(SkillBlade.CenterOf(slot), 0f);
                    SkillBlade.Face face = rows[i][slot];
                    face.Key = column == 1 && i == 3 ? new[] { "Q / LT", "E / RT", "R / Y" }[slot] : new[] { "Q", "E", "R" }[slot];
                    SkillBlade.Paint(b, face);
                    SkillBlade.Glow(b, face, column == 1 && face.Ready ? t : 9f, column == 1 && face.InUse ? t : 9f, column == 1 ? 9f : 0.2f, t, 1f);
                    b.Restore();
                }
                b.Save();
                b.Move(SkillBlade.CenterOf(2), 58f);
                if (i == 0)
                {
                    SkillBlade.Buff(b, "3RD", 1f, 1f, column == 1 ? Mathf.Exp(-8f * t) : 0f, new Color(0.55f, 1f, 0.55f));
                }
                b.Restore();
                if (i == 3)
                {
                    b.Save();
                    b.Move(-120f, 58f);
                    SkillBlade.NameFace(b, ShapeBrush.Width("PLAYER 2", 11f, 0.05f), Players[1]);
                    b.Text("PLAYER 2", 0f, -5.5f, 11f, 0.5f, Skin.On(Players[1]), 0.05f);
                    b.Restore();
                }
                b.Restore();
            }
        }
    }

    // 右上の札（PlayerBlade）: 左の列は時刻で動く演出（撃破・首位・追い抜き・手配書・虹色）、真ん中はふつうの札、右はアイテムのモード。
    private static void Plates(ShapeBrush b, float width, float t)
    {
        Stage(b, width);
        string[] bank = { "301", "12.4K", "61", "1,041", "8" };
        string[] coins = { "50", "118", "65", "7", "104" };
        for (int kind = 0; kind < 3; kind++)
        {
            for (int i = 0; i < 5; i++)
            {
                b.Save();
                if (kind == 2 && i > 1)
                {
                    b.Restore();
                    continue;
                }
                b.Move(kind < 2 ? -580f + kind * 620f : 760f, 400f - i * (kind < 2 ? 170f : 84f));
                b.Scale(kind < 2 ? 1.65f : 1f);
                float grey = kind == 0 && i == 0 ? 1f : 0f;
                var face = new PlayerBlade.Face
                {
                    Rank = i + 1, Scored = true, Color = Players[i % 4], BankColor = Skin.Gold, Bank = bank[i], Coins = coins[i], Kills = i == 1 ? "12" : "2", Falls = "1",
                    Bag = kind == 2, Crown = i == 0, Grey = grey,
                };
                PlayerBlade.PaintPlate(b, face);
                PlayerBlade.PaintContent(b, face);
                Rect name = PlayerBlade.Of(face.Bag).Name;
                b.Text("PLAYER " + (i + 1), PlayerBlade.X(name.xMin), PlayerBlade.Y(name.center.y) - 6f, 12f, 0f, Color.white, 0.03f);
                Rect logo = PlayerBlade.Of(face.Bag).Logo;
                b.Regular(new Vector2(PlayerBlade.X(logo.center.x), PlayerBlade.Y(logo.center.y)), 10f, 14, 0f, new Color(0.6f, 0.95f, 0.3f));
                if (kind == 0)
                {
                    switch (i)
                    {
                        case 0:
                            PlayerBlade.Crack(b, 1f);
                            PlayerBlade.RowText(b, "RESPAWN 2.4", Skin.Ink, Color.white, 1f);
                            break;
                        case 1:
                            PlayerBlade.Veil(b, new Color(1f, 1f, 1f, 0.55f * Mathf.Clamp01(1f - t / 0.5f)));
                            PlayerBlade.Ripple(b, Players[1], Mathf.Clamp01(t));
                            PlayerBlade.Overtake(b, new Color(0.36f, 1f, 0.55f), 2, Mathf.Clamp01(t), false);
                            break;
                        case 2:
                            PlayerBlade.Gain(b, "+61", false, Mathf.Clamp01(t), 0.11f, 0.14f);
                            break;
                        case 3:
                            PlayerBlade.Veil(b, new Color(0.95f, 0.12f, 0.08f, 0.25f));
                            PlayerBlade.Poster(b, false, Mathf.Clamp01(t * 6f), Mathf.Clamp01(t * 1.2f - 0.2f), 0f);
                            PlayerBlade.Stamp(b, Mathf.Clamp01(t * 6f), Mathf.Clamp01(t * 1.2f - 0.2f), 1f, 1f);
                            break;
                        default:
                            PlayerBlade.Rainbow(b, t, 1f);
                            PlayerBlade.RowText(b, "JACKPOT!", Skin.Ink, Color.HSVToRGB(Mathf.Repeat(t, 1f), 0.45f, 1f), 1f);
                            break;
                    }
                }
                b.Restore();
            }
        }
    }

    // 後ろの 3D の画面の代わり（画面の色に染めた、空と足場）。
    private static void World(ShapeBrush b, float width, Color accent)
    {
        Color deep = Color.Lerp(accent, Skin.Ink, 0.72f);
        Color mid = Color.Lerp(accent, Skin.Ink, 0.38f);
        b.Quad(new Vector2(-width, -540f), new Vector2(width, -540f), new Vector2(width, 540f), new Vector2(-width, 540f), Color.Lerp(accent, Color.white, 0.35f),
            Color.Lerp(accent, Color.white, 0.35f), mid, mid);
        for (int i = 0; i < 14; i++)
        {
            float h = 120f + 260f * ActParts.Noise(3, i);
            b.Rect(-900f + i * 150f, -540f + h * 0.5f, 96f, h, Color.Lerp(mid, Color.white, 0.12f));
        }
        b.Rect(420f, -330f, 900f, 70f, deep);
        b.Rect(420f, -292f, 900f, 8f, Color.Lerp(accent, Color.white, 0.6f));
    }

    private static void Person(ShapeBrush b, float x, float y, float h, Color c)
    {
        b.Save();
        b.Move(x, y);
        b.Scale(h);
        b.Regular(new Vector2(0f, 0.9f), 0.09f, 16, 0f, c);
        b.Quad(new Vector2(-0.10f, 0.5f), new Vector2(0.10f, 0.5f), new Vector2(0.14f, 0.8f), new Vector2(-0.14f, 0.8f), c);
        b.Quad(new Vector2(-0.10f, 0f), new Vector2(-0.03f, 0f), new Vector2(0.02f, 0.5f), new Vector2(-0.10f, 0.5f), c);
        b.Quad(new Vector2(0.06f, 0f), new Vector2(0.13f, 0f), new Vector2(0.10f, 0.5f), new Vector2(-0.02f, 0.5f), c);
        b.Restore();
    }

    private static void Menu(ShapeBrush b, float width, float t, int index)
    {
        Color accent = Accents[index];
        World(b, width, accent);
        float left = -width * 0.5f;
        float right = width * 0.5f;

        // 右: 後ろの大きな名前（見える幅に収める。塗りと縁の 2 段）。
        float size = 1060f / ShapeBrush.Width(Items[index], 1f, -0.02f);
        b.Save();
        b.Lean(0.2f);
        b.Text(Items[index], right + 24f, 60f, size, 1f, new Color(1f, 1f, 1f, 0.94f), -0.02f);
        b.TextOutline(Items[index], right + 24f, 60f - size * 1.18f, size, 1f, 5f, new Color(1f, 1f, 1f, 0.55f), -0.02f);
        b.Restore();
        Person(b, 520f, -470f, 930f, Skin.Ink);

        // 左: 紙の面。
        const float edge = -40f;
        MenuField.Paint(b, new Rect(left, -540f, edge - left, 1080f), accent, Items[index], t);

        // 見出し。
        Heading(b, left, 540f, "MAIN MENU", accent);

        // 項目。
        for (int i = 0; i < Items.Length; i++)
        {
            float y = 210f - i * 96f;
            bool on = i == index;
            b.Save();
            b.Move(left + 390f + (on ? 34f : 0f), y);
            MenuItem(b, on ? 600f : 520f, on ? 84f : 66f, Items[i], accent, on, t, i);
            b.Restore();
        }
        Wire(b, new Vector2(left + 84f, 420f), new Vector2(left + 84f, 210f - index * 96f), accent, t);

        // 説明の札。
        b.Save();
        b.Move(right - 400f, -330f);
        Skin.Plate(b, 700f, 120f, Skin.Paper, accent, new Vector2(-9f, -9f), 0.22f);
        b.Rect(-90f, 14f, 420f, 16f, Skin.Ink);
        b.Rect(-130f, -20f, 340f, 16f, Skin.Ink);
        b.Restore();
        Hints(b, width, accent);
    }

    private static void Heading(ShapeBrush b, float left, float top, string text, Color accent)
    {
        float w = ShapeBrush.Width(text, 56f, 0.02f) + 260f;
        b.Save();
        b.Move(left + w * 0.5f - 40f, top - 62f);
        Skin.Plate(b, w, 150f, Skin.Ink, accent, new Vector2(16f, -12f), 0f);
        Skin.WordTexture(b, text, w, 150f, 150f, 70f, -22f, Skin.InkLift);
        b.Restore();
        b.Save();
        b.Move(left + 130f, top - 104f);
        b.Lean(0.2f);
        b.Text(text, 0f, 0f, 56f, 0f, Color.white, 0.02f);
        b.Restore();
        Skin.Anchor(b, left + 84f, top - 78f, 24f, accent, Skin.Ink);
    }

    private static void MenuItem(ShapeBrush b, float w, float h, string text, Color accent, bool on, float t, int i)
    {
        if (on)
        {
            Skin.Plate(b, w, h, Skin.Ink, accent, new Vector2(-10f, -9f), 0.24f);
            Skin.WordTexture(b, text, w, h, h * 1.25f, 150f, -h * 0.2f, Skin.InkLift);
            ActParts.Chevrons(b, w * 0.5f - 96f, 0f, 30f, 3, 1, t * 5f % 4f, accent);
        }
        else
        {
            Skin.Blade(b, w, h, Color.white, 0.24f);
            b.Slant(-w * 0.5f + 7f, 0f, 14f, h, Skin.Lean, Skin.Ink);
            Skin.Ticks(b, w * 0.5f - 46f, 0f, h * 0.34f, 5f, 6f, 3, Skin.PaperDim);
        }
        float size = on ? 40f : 30f;
        b.Save();
        b.Move(-w * 0.5f + (on ? 64f : 56f), -size * 0.5f);
        b.Lean(0.2f);
        b.Text(text, 0f, 0f, size, 0f, on ? Color.white : Skin.Ink, 0.02f);
        b.Restore();
    }

    // 見出しの菱形から、選んでいる項目へ張るワイヤーと、先のアンカー（題字と同じ形）。
    private static void Wire(ShapeBrush b, Vector2 from, Vector2 to, Color accent, float t)
    {
        b.Line(from, to, 7f, Skin.Ink);
        Skin.Anchor(b, to.x, to.y, 24f, Skin.Ink, accent);
    }

    private static void Hints(ShapeBrush b, float width, Color accent)
    {
        b.Rect(0f, -512f, width + 4f, 56f, Skin.Ink);
        b.Rect(0f, -484f, width + 4f, 4f, accent);
        float x = width * 0.5f - 560f;
        foreach (string key in new[] { "ENTER", "ESC", "F1" })
        {
            float w = ShapeBrush.Width(key, 17f, 0.04f) + 26f;
            b.Slant(x + w * 0.5f, -513f, w, 32f, Skin.Lean, Skin.Paper);
            b.Text(key, x + w * 0.5f, -521f, 17f, 0.5f, Skin.Ink, 0.04f);
            b.Rect(x + w + 66f, -513f, 84f, 14f, Color.white);
            x += w + 150f;
        }
    }

    private static readonly string[] StageNames =
    {
        "ATHLETIC", "SKYLINE DAY", "SKYLINE NIGHT", "CRATER", "FROST COAST", "ORBITAL STATION", "SECRET LAB", "SWEET KITCHEN", "VAMPIRE MANOR", "STORM STADIUM", "FROZEN WHARF", "BACK ALLEY",
        "AUTUMN WOODS", "AQUARIUM", "KARAKURI HOUSE", "RANDOM",
    };

    // 1 行の札（一覧用。左の端が x、真ん中の高さが y）。
    private static void Row(ShapeBrush b, float x, float y, float w, float h, string text, Color accent, bool on, float size, float t)
    {
        b.Save();
        b.Move(x + w * 0.5f, y);
        if (on)
        {
            Skin.Plate(b, w, h, Skin.Ink, accent, new Vector2(-8f, -7f), 0.24f);
            ActParts.Chevrons(b, w * 0.5f - 54f, 0f, 20f, 3, 1, t * 5f % 4f, accent);
        }
        else
        {
            Skin.Blade(b, w, h, Color.white, 0.24f);
            b.Slant(-w * 0.5f + 5f, 0f, 10f, h, Skin.Lean, Skin.Ink);
        }
        b.Move(-w * 0.5f + 34f, -size * 0.5f);
        b.Lean(0.2f);
        b.Text(text, 0f, 0f, size, 0f, on ? Color.white : Skin.Ink, 0.02f);
        b.Restore();
    }

    private static void Stage(ShapeBrush b, float width)
    {
        b.Quad(new Vector2(-width, -540f), new Vector2(width, -540f), new Vector2(width, 540f), new Vector2(-width, 540f), new Color(0.74f, 0.86f, 0.98f), new Color(0.74f, 0.86f, 0.98f),
            new Color(0.2f, 0.42f, 0.82f), new Color(0.2f, 0.42f, 0.82f));
        for (int i = 0; i < 16; i++)
        {
            float h = 90f + 210f * ActParts.Noise(3, i);
            b.Rect(-960f + i * 130f, -540f + h * 0.5f, 84f, h, new Color(0.72f, 0.8f, 0.9f));
        }
        foreach (Rect box in new[] { new Rect(0f, -210f, 760f, 60f), new Rect(-640f, -30f, 280f, 30f), new Rect(620f, 30f, 280f, 30f), new Rect(20f, 170f, 220f, 26f) })
        {
            b.Rect(box.x, box.y, box.width, box.height, new Color(0.16f, 0.21f, 0.36f));
            b.Rect(box.x, box.y + box.height * 0.5f, box.width, 8f, new Color(1f, 0.6f, 0.15f));
        }
    }

    private static void Stages(ShapeBrush b, float width, float t, int index)
    {
        Color accent = new Color(0.68f, 0.45f, 1f);
        Color mode = Accents[0];
        Stage(b, width);
        float left = -width * 0.5f;
        float right = width * 0.5f;
        const float edge = 40f;
        MenuField.Paint(b, new Rect(left, -540f, edge - left, 1080f), mode, "STAGE", t);
        Heading(b, left, 540f, "STAGE SELECT", mode);
        for (int i = 0; i < StageNames.Length; i++)
        {
            float x = left + 118f + (i % 2) * 414f;
            float y = 280f - (i / 2) * 78f;
            if (i != index)
            {
                Row(b, x, y, 390f, 56f, StageNames[i], accent, false, 21f, t);
            }
        }
        Vector2 at = new Vector2(left + 118f + (index % 2) * 414f, 280f - (index / 2) * 78f);
        Wire(b, new Vector2(left + 84f, 420f), new Vector2(at.x - 34f, at.y), accent, t);
        Row(b, at.x, at.y, 420f, 66f, StageNames[index], accent, true, 24f, t);
        // 右: ステージの名前の面（画面の端まで）と説明。
        float w = ShapeBrush.Width(StageNames[index], 62f, 0.01f) + 240f;
        b.Save();
        b.Move(right - w * 0.5f + 60f, 400f);
        Skin.Plate(b, w, 128f, Skin.Ink, accent, new Vector2(-16f, -12f));
        Skin.WordTexture(b, StageNames[index], w, 128f, 150f, 40f, -26f, Skin.InkLift);
        b.Move(-w * 0.5f + 80f, -30f);
        b.Lean(0.2f);
        b.Text(StageNames[index], 0f, 0f, 62f, 0f, Color.white, 0.01f);
        b.Restore();
        b.Save();
        b.Move(right - 360f, -400f);
        Skin.Plate(b, 640f, 110f, Skin.Paper, accent, new Vector2(-9f, -9f), 0.22f);
        b.Rect(-70f, 14f, 420f, 16f, Skin.Ink);
        b.Rect(-110f, -20f, 340f, 16f, Skin.Ink);
        b.Restore();
        Hints(b, width, mode);
    }

    private static void Options(ShapeBrush b, float width, float t, int index)
    {
        Color accent = Accents[4];
        World(b, width, accent);
        float left = -width * 0.5f;
        const float edge = 150f;
        MenuField.Paint(b, new Rect(left, -540f, edge - left, 1080f), accent, "OPTIONS", t);
        Heading(b, left, 540f, "OPTIONS", accent);
        string[] rows = { "MASTER VOLUME", "BGM VOLUME", "SE VOLUME", "DISPLAY", "RESOLUTION", "VSYNC", "LANGUAGE" };
        string[] values = { "80", "60", "100", "FULLSCREEN", "1920 X 1080", "ON", "" };
        for (int i = 0; i < rows.Length; i++)
        {
            float y = 250f - i * 82f;
            bool on = i == index;
            float w = on ? 940f : 900f;
            Row(b, left + 118f, y, w, on ? 70f : 60f, rows[i], accent, false, on ? 26f : 23f, t);
            if (on)
            {
                b.Save();
                b.Move(left + 118f + w * 0.5f, y);
                Skin.Plate(b, w, 70f, Skin.Ink, accent, new Vector2(-8f, -7f), 0.24f);
                b.Restore();
                b.Save();
                b.Move(left + 118f + 34f, y - 13f);
                b.Lean(0.2f);
                b.Text(rows[i], 0f, 0f, 26f, 0f, Color.white, 0.02f);
                b.Restore();
            }
            float cx = left + 118f + w - 230f;
            Color ink = on ? Color.white : Skin.Ink;
            if (i < 3)
            {
                Skin.Gauge(b, cx - 20f, y, 260f, 26f, 10, float.Parse(values[i]) / 100f, accent, on ? Skin.InkLift : Skin.PaperDim, 4f);
                b.Text(values[i], cx + 178f, y - 11f, 22f, 1f, ink, 0.02f);
            }
            else
            {
                b.Text(values[i], cx, y - 11f, 22f, 0.5f, ink, 0.02f);
                b.Triangle(new Vector2(cx - 190f, y), new Vector2(cx - 174f, y + 12f), new Vector2(cx - 174f, y - 12f), on ? accent : Skin.PaperDim);
                b.Triangle(new Vector2(cx + 190f, y), new Vector2(cx + 174f, y + 12f), new Vector2(cx + 174f, y - 12f), on ? accent : Skin.PaperDim);
            }
        }
        Wire(b, new Vector2(left + 84f, 420f), new Vector2(left + 84f, 250f - index * 82f), accent, t);
        Hints(b, width, accent);
    }

    private static readonly Color[] Players = { new Color(1f, 0.55f, 0.18f), new Color(0.92f, 0.32f, 0.78f), new Color(0.3f, 0.82f, 0.36f), new Color(0.28f, 0.48f, 1f) };

    private static void Hud(ShapeBrush b, float width, float t, int index)
    {
        Stage(b, width);
        float left = -width * 0.5f;
        float right = width * 0.5f;
        b.Save();
        b.Move(0f, 540f);
        HudSkin.Timer(b, 250f, 92f, 30f, "TIME", "2:47", Color.white, new Color(0.31f, 0.84f, 1f), 0.62f, 1f);
        b.Restore();
        for (int i = 0; i < 4; i++)
        {
            b.Save();
            b.Move(right - PlayerBlade.Width * 0.5f - 12f - (i == 0 ? 14f : 0f), 540f - 16f - PlayerBlade.Height * 0.5f - i * (PlayerBlade.Height + 14f));
            var face = new PlayerBlade.Face
            {
                Rank = i + 1, Scored = true, Color = Players[i], BankColor = new Color(0.31f, 0.84f, 1f),
                Bank = new[] { "301", "238", "61", "41" }[i], Coins = new[] { "50", "18", "165", "70" }[i], Kills = "2", Falls = "1", Crown = i == 0,
            };
            PlayerBlade.PaintPlate(b, face);
            PlayerBlade.PaintContent(b, face);
            b.Text("PLAYER " + (i + 1), PlayerBlade.X(120f), 14f, 12f, 0f, Color.white, 0.03f);
            b.Restore();
        }
        var teal = new Color(0.13f, 0.85f, 0.78f);
        for (int i = 0; i < 3; i++)
        {
            b.Save();
            b.Move(SkillBlade.CenterOf(i), -540f + 48f);
            SkillBlade.Paint(b, new SkillBlade.Face
            {
                IsSuper = i == 2, Ready = i == 0, Fill = i == 0 ? 1f : i == 1 ? 0.4f : 0.64f, Line = 1f, Text = i == 1 ? "6" : i == 2 ? "64%" : "CLOAK",
                Label = new[] { "CLOAK", "ROCKET", "CASTLE IN THE AIR" }[i], Key = new[] { "Q", "E", "R" }[i],
            });
            b.Restore();
        }
        var notices = new (string title, int seconds, Color color, bool rainbow)[] { ("BANK MOVES", 10, new Color(0.31f, 0.84f, 1f), false), ("HOT AREA", 24, new Color(1f, 0.55f, 0.15f), false), ("JACKPOT", 9, Color.white, true) };
        for (int i = 0; i < notices.Length; i++)
        {
            const float lean = 250f * 0.12f / 92f;
            float y = 540f - 4f - 18f - i * 40f;
            float x = 125f - lean * (540f - y) + 4f + 130f;
            b.Save();
            b.Move(i == 2 ? 154f + 130f : x, y);
            NoticeBlade.Paint(b, 260f, lean, true, notices[i].color, notices[i].rainbow, t, 0f);
            b.Text(notices[i].title, NoticeBlade.LeftAt(260f, lean) + 14f, NoticeBlade.Middle - 6f, 12f, 0f, Color.white, 0.04f);
            Vector2 at = NoticeBlade.SecondsAt(260f, lean);
            b.Text(notices[i].seconds.ToString(), at.x, at.y - 8.5f, 17f, 0.5f, Skin.Ink);
            b.Restore();
        }
        var guides = new (Vector2 at, GuideMark mark, Color color, string text, float angle, Vector2 arrow)[]
        {
            (new Vector2(right - 146f, 40f), GuideMark.Bank, new Color(0.31f, 0.84f, 1f), "BANK", 0f, new Vector2(110f, 0f)),
            (new Vector2(left + 146f, -120f), GuideMark.Fruit, new Color(1f, 0.55f, 0.15f), "HOT AREA", 180f, new Vector2(-110f, 0f)),
            (new Vector2(-420f, 540f - 90f), GuideMark.Person, Players[2], "PLAYER 3", 90f, new Vector2(0f, 48f)),
        };
        foreach (var guide in guides)
        {
            b.Save();
            b.Move(guide.at);
            GuideBlade.Paint(b, guide.mark, guide.color, false, t);
            b.Text(guide.text, GuideBlade.TextCenter(0f), -6.5f, 12f, 0.5f, Color.white, 0.03f);
            GuideBlade.Pointer(b, guide.arrow, 32f, guide.angle, guide.color);
            b.Restore();
        }
    }

    // 観戦の帯（人数は 0 なら 4 人、1 なら 8 人）。
    private static void Board(ShapeBrush b, float w, float t, int index)
    {
        Color[] colors = { new Color(1f, 0.53f, 0.16f), new Color(0.26f, 0.47f, 1f), new Color(0.3f, 0.82f, 0.36f), new Color(0.95f, 0.3f, 0.75f),
            new Color(1f, 0.85f, 0.25f), new Color(0.6f, 0.4f, 1f), new Color(0.2f, 0.85f, 0.85f), new Color(0.95f, 0.3f, 0.3f) };
        int count = index == 0 ? 4 : 8;
        b.Rect(0f, 0f, w, 1080f, new Color(0.42f, 0.62f, 0.86f));
        float scale = Mathf.Min(1.15f, (w - 40f - 8f * (count - 1)) / (count * SpectatorBlade.Width));
        float step = SpectatorBlade.Width * scale + 8f;
        string[] names = { "KITE", "DEGU", "CPU3", "CPU4", "NAMELONG12", "MIO", "RIN", "SORA" };
        for (int i = 0; i < count; i++)
        {
            var f = new SpectatorBlade.Face
            {
                Rank = i + 1, Scored = i < 6, Color = colors[i], BankColor = new Color(1f, 0.85f, 0.32f), Grey = i == 3 ? 1f : 0f, Number = "P" + (i + 1), BankLabel = "BANK",
                Bank = i == 0 ? "1240" : (300 - i * 37).ToString(), Coins = (i * 43 % 120).ToString(), Record = (i % 4) + "/" + (i % 3), Combo = (3 + i).ToString(), Crown = i == 0,
                Wanted = i == 2, Away = i == 5, Viewed = i == 1, Items = index == 0,
            };
            b.Save();
            b.Move((i - (count - 1) * 0.5f) * step, -540f + 12f + SpectatorBlade.Height * scale * 0.5f + (i == 1 ? 6f : 0f));
            b.Scale(scale);
            SpectatorBlade.Paint(b, f);
            b.Text(names[i], SpectatorBlade.NameLeft, SpectatorBlade.RowY - 6.5f, 13f, 0f, Color.white, 0.02f);
            b.Diamond(new Vector2(SpectatorBlade.LogoX, SpectatorBlade.RowY), 12f, new Color(1f, 1f, 1f, 0.5f));
            SpectatorBlade.Mini(b, SpectatorBlade.MiniX(0), SpectatorBlade.MiniY, "Q", "READY", false, true, false, 1f, -1f, 1, 0f, false, f.Grey, t);
            SpectatorBlade.Mini(b, SpectatorBlade.MiniX(1), SpectatorBlade.MiniY, "E", "4.2", false, false, false, 0.55f, -1f, 2, 1.4f, false, f.Grey, t);
            SpectatorBlade.Mini(b, SpectatorBlade.MiniX(2), SpectatorBlade.MiniY, "R", i == 1 ? "100%" : "57.4%", true, i == 1, false, i == 1 ? 1f : 0.574f, 1f, 1, 0f, false, f.Grey, t);
            if (i == 3)
            {
                SpectatorBlade.Shade(b, false);
                b.Text("RESPAWN 2.4", 0f, -14f, 16f, 0.5f, Color.white, 0.04f);
            }
            b.Restore();
        }
    }

    // 実績などの知らせ。上から実績・熟練度・ミッション。
    private static void Toasts(ShapeBrush b, float w, float t)
    {
        b.Rect(0f, 0f, w, 1080f, new Color(0.42f, 0.62f, 0.86f));
        Color[] colors = { new Color(1f, 0.8f, 0.28f), new Color(0.36f, 0.92f, 1f), new Color(0.4f, 0.95f, 0.55f) };
        string[] words = { "UNLOCK", "MASTERY", "MISSION" };
        string[] heads = { "ACHIEVEMENT UNLOCKED", "MASTERY LEVEL UP", "MISSION COMPLETE" };
        string[] names = { "FIRST KNOCKOUT", "STORM RUNNER  LV 5", "BANK 300 COINS" };
        string[] details = { "REWARD: TITLE 'ROOKIE'", "NEXT REWARD AT LV 10", "+300 P" };
        for (int i = 0; i < 3; i++)
        {
            b.Save();
            b.Move(0f, 200f - 200f * i);
            b.Scale(1.5f);
            ToastBlade.Plate(b, colors[i], words[i]);
            if (i == 0) ToastBlade.Star(b, 1f, 1f);
            if (i == 1) ToastBlade.Badge(b, "5", "LV", colors[i], 1f);
            if (i == 2) ToastBlade.Badge(b, "P", "+300", colors[i], 1f);
            b.Text(heads[i], ToastBlade.TextLeft(29f), 29f - 5.5f, 11f, 0f, colors[i], 0.03f);
            b.Text(names[i], ToastBlade.TextLeft(2f), 2f - 10.5f, 21f, 0f, Color.white, 0.03f);
            b.Text(details[i], ToastBlade.TextLeft(-27f), -27f - 5.75f, 11.5f, 0f, new Color(0.86f, 0.9f, 1f), 0.03f);
            b.Restore();
        }
    }

    // 頭上のバッグ・ルーレット・吹き出し・投票の印・ピン（2 倍）。
    private static void Small(ShapeBrush b, float w, float t)
    {
        b.Rect(0f, 0f, w, 1080f, new Color(0.42f, 0.62f, 0.86f));
        b.Save();
        b.Move(-500f, 260f);
        b.Scale(2f);
        BagBlade.Plate(b, true);
        BagBlade.Cooldown(b, 1, 0.6f, "12");
        BagBlade.Cross(b, 2, 1f);
        b.Restore();
        b.Save();
        b.Move(-500f, -120f);
        b.Scale(2f);
        BagBlade.Plate(b, false);
        BagBlade.Cooldown(b, 0, 0.3f, "4");
        b.Restore();
        Color[] colors = { new Color(0.3f, 0.34f, 0.44f), new Color(0.9f, 0.16f, 0.2f), Skin.InkLift, new Color(0.9f, 0.16f, 0.2f), Skin.InkLift, new Color(1f, 0.86f, 0.35f) };
        string[] numbers = { "0.5", "0.8", "1", "1.2", "1.5", "2" };
        b.Save();
        b.Move(60f, 200f);
        b.Scale(2.4f);
        RouletteBlade.Wheel(b, 47f, 30f, colors, numbers, 5);
        RouletteBlade.Number(b, "2 JACKPOT!", new Vector2(0f, -70f), 17f, new Color(1f, 0.5f, 0.9f), true);
        b.Restore();
        b.Save();
        b.Move(60f, -280f);
        b.Scale(2.4f);
        RouletteBlade.Wheel(b, 47f, 100f, colors, numbers, -1);
        b.Restore();
        b.Save();
        b.Move(520f, 200f);
        b.Scale(2f);
        Vector2 at = SocialBlade.Bubble(b, 130f, 42f, new Color(1f, 0.6f, 0.2f));
        b.Text("NICE!", at.x, at.y - 8f, 16f, 0.5f, Skin.Ink, 0.03f);
        b.Move(0f, -120f);
        SocialBlade.Vote(b, 40f);
        b.Move(110f, 0f);
        SocialBlade.Pin(b, 30f, new Color(1f, 0.53f, 0.16f), new Color(1f, 0.3f, 0.3f));
        HeadBlade.Word(b, "ENEMY  24M", 0f, -44f, 13f, 0.5f, Color.white);
        HeadBlade.Word(b, "KITE", 0f, -64f, 10.5f, 0.5f, new Color(1f, 0.53f, 0.16f));
        b.Restore();
    }

    // チュートリアルの札・キー・合図、ステージの危険の予告の帯。
    // 試合の始まりの帯（index 0: 4 人、1: 8 人）
    private static void Bands(ShapeBrush b, float w, float t, int index)
    {
        b.Rect(0f, 0f, w, 1080f, new Color(0.3f, 0.42f, 0.56f));
        string stage = index == 0 ? "SKYLINE NIGHT" : "ORBITAL STATION";
        Color accent = index == 0 ? new Color(1f, 0.42f, 0.72f) : new Color(0.45f, 0.62f, 1f);
        b.Save();
        b.Move(0f, 540f);
        IntroBands.Band(b, w, true, accent, stage, -60f - t * 30f, 118f + IntroBands.NameWidth(stage) + 30f);
        IntroBands.Name(b, w, stage, t - 0.35f, accent);
        int percent = Mathf.Clamp(Mathf.FloorToInt((t - 0.45f) / 1.55f * 100f), 0, 100);
        bool glitch = Mathf.Repeat(t, 0.3f) < 0.1f;
        IntroBands.Loading(b, w, percent, percent >= 100, Mathf.Repeat(t, 0.2f) > 0.08f, glitch, Mathf.FloorToInt(t * 24f), accent);
        b.Restore();
        b.Save();
        b.Move(0f, -540f);
        IntroBands.Band(b, w, false, accent, stage, -300f + t * 30f, 0f);
        int count = index == 0 ? 4 : 8;
        Color[] colors = { new Color(0.25f, 0.75f, 1f), new Color(1f, 0.45f, 0.3f), new Color(0.6f, 0.9f, 0.3f), new Color(1f, 0.8f, 0.25f), new Color(0.75f, 0.5f, 1f), new Color(1f, 0.5f, 0.75f), new Color(0.3f, 0.9f, 0.75f), new Color(0.8f, 0.82f, 0.88f) };
        string[] names = { "DEGUNATSU", "MIO", "KAITO_77", "R", "LONGPLAYERNAME", "ACE", "NANASHI", "CPU 8" };
        float gap = 10f;
        float plate = Mathf.Min(380f, (w - 70f - gap * (count - 1)) / count);
        for (int i = 0; i < count; i++)
        {
            float x = (i - (count - 1) * 0.5f) * (plate + gap);
            b.Save();
            b.Move(x, IntroBands.Height * 0.5f - 2f);
            IntroBands.Plate(b, plate, colors[i], 0f);
            Vector2 span = IntroBands.TextSpan(plate, 14f);
            float size = Mathf.Min(23f, 23f * (span.y - span.x) / ShapeBrush.Width(names[i], 23f, 0.03f));
            b.Text(names[i], (span.x + span.y) * 0.5f, 14f - size * 0.5f, size, 0.5f, Skin.On(colors[i]), 0.03f);
            Vector2 low = IntroBands.TextSpan(plate, -31f);
            b.Text("STORM RUNNER", low.x, -31f - 5f, 10f, 0f, Color.white, 0.04f);
            Vector2 logo = IntroBands.LogoAt(plate);
            b.Ring(logo, 26f, 5f, 24, 0f, colors[i]);
            if (i < 2)
            {
                b.Save();
                b.Move(-plate * 0.5f + 90f, 52f);
                IntroBands.Tag(b, 150f, 24f, colors[i]);
                b.Text("SKY WALKER", 4f, -4.5f, 9f, 0.5f, Color.white, 0.04f);
                b.Restore();
            }
            b.Restore();
        }
        b.Restore();
    }

    // 結果の画面の札（1 位の札・見出し・表の列）
    private static void Result(ShapeBrush b, float w, float t)
    {
        b.Rect(0f, 0f, w, 1080f, new Color(0.07f, 0.12f, 0.2f));
        var blue = new Color(0.25f, 0.7f, 1f);
        b.Save();
        b.Move(-430f, 40f);
        ResultBlade.Hero(b, 780f, 748f, blue, new Vector2(0f, 128f), -66f, t * 20f, 0f, "BANK");
        b.Save();
        b.Move(-226f, 300f);
        ResultBlade.Place(b, 96f, "1", 1);
        b.Restore();
        HudGlyphs.Crown(b, 0f, 320f, 112f, Skin.Gold);
        b.Text("DEGUNATSU", -18f, -155f, 42f, 0.5f, Color.white, 0.03f);
        HudGlyphs.Bank(b, -150f, -230f, 70f, Skin.Gold);
        b.Text("1,240", -100f, -261f, 62f, 0f, Skin.Gold, 0.03f);
        b.Restore();
        b.Save();
        b.Move(-150f, 490f);
        ResultBlade.Tab(b, 250f, 46f, true);
        b.Text("1  RANKING", 0f, -7.5f, 15f, 0.5f, Skin.Ink, 0.03f);
        b.Move(264f, 0f);
        ResultBlade.Tab(b, 250f, 46f, false);
        b.Text("2  STATS", 0f, -7.5f, 15f, 0.5f, new Color(0.8f, 0.85f, 0.92f), 0.03f);
        b.Restore();
        b.Save();
        b.Move(480f, 60f);
        ResultBlade.Table(b, 760f, 600f);
        ResultBlade.Column(b, -140f, 200f, 220f, 84f, blue, true);
        ResultBlade.Column(b, 110f, 200f, 220f, 84f, new Color(1f, 0.45f, 0.3f), false);
        b.Move(0f, 260f);
        ResultBlade.Place(b, 36f, "2", 2);
        b.Move(-200f, -220f);
        ResultBlade.Stamp(b, 80f, Mathf.Repeat(t, 0.4f), Skin.Gold);
        b.Restore();
    }

    private static void Lesson(ShapeBrush b, float w, float t)
    {
        var accent = new Color(0.3f, 0.9f, 1f);
        var done = new Color(0.45f, 1f, 0.55f);
        b.Rect(0f, 0f, w, 1080f, new Color(0.42f, 0.62f, 0.86f));
        b.Save();
        b.Move(-LessonBlade.Width * 0.5f, -430f);
        LessonBlade.Panel(b, LessonBlade.Height, 1f, 4, 10, t, 0.5f, 0f, accent, done);
        float y = 104f;
        b.Text("REEL IN", LessonBlade.LeftAt(y), y, 25f, 0f, Color.white, 0.02f);
        b.Text("2 / 3", LessonBlade.RightAt(y, LessonBlade.Height), y - 3f, 30f, 1f, done, 0.02f);
        y = 50f;
        float x = LessonBlade.LeftAt(y + 18f);
        b.Text("HOLD", x, y + 9f, 17f, 0f, Color.white, 0.02f);
        x += 90f;
        float lift = LessonBlade.Key(b, x, y, 56f, 36f, true, 0.6f, accent);
        b.Text("W", x + 28f, y + 10f + lift, 16f, 0.5f, Skin.Ink, 0f);
        x += 72f;
        lift = LessonBlade.Key(b, x, y, 96f, 36f, false, 0f, accent);
        b.Text("SPACE", x + 48f, y + 10f + lift, 16f, 0.5f, Skin.Ink, 0f);
        y = 18f;
        b.Text("SHORTENS THE WIRE", LessonBlade.LeftAt(y), y, 13f, 0f, new Color(0.72f, 0.78f, 0.9f), 0.02f);
        b.Restore();
        b.Save();
        b.Move(-300f, 60f);
        LessonBlade.Signal(b, 60f, 74f, new Color(1f, 0.86f, 0.3f), false);
        b.Move(260f, 0f);
        LessonBlade.Signal(b, 70f, 52f, new Color(1f, 0.22f, 0.18f), true);
        b.Restore();
        b.Save();
        b.Move(0f, 280f);
        AlarmBlade.Paint(b, w, 86f, 420f, t, true);
        b.Text("BLIZZARD IN 3", 0f, -15f, 30f, 0.5f, AlarmBlade.Tone(true), 0.04f);
        b.Restore();
    }
}
