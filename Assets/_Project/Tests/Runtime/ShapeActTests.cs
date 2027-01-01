using System;
using System.Collections.Generic;
using Airerage.Runtime.Audio;
using Airerage.Runtime.UI;
using Airerage.Runtime.UI.Shapes;
using NUnit.Framework;
using UnityEngine;

namespace Airerage.Runtime.Tests
{
    /// <summary>
    /// 図形で描く演出（docs/29 6 章。UI/Shapes の筆 ShapeBrush と、*Act・*Cut・TitleOpening）: どの演出も「今の時刻」だけから 1 枚を描くので、始まる前から
    /// 終わった後まで細かい刻みで描かせて、例外が出ない・座標が有限の値・三角形の番号が正しい・終わったら何も残らないことを、全部まとめて確かめる。
    /// </summary>
    public sealed class ShapeActTests
    {
        private const float Width = 1920f;
        private static readonly Color Blue = new Color(0.25f, 0.72f, 1f);

        // ---- 筆 ----

        [Test]
        public void Brush_ClipHalf_KeepsOnlyTheInside()
        {
            ShapeBrush b = Begin();
            b.ClipHalf(new Vector2(20f, 0f), Vector2.left);
            b.Rect(0f, 0f, 100f, 100f, Color.white);
            // 縁のぼかしの帯は、切った線の外へ 1 ピクセルだけ出てよい。
            Assert.That(Bounds(b).xMax, Is.LessThanOrEqualTo(21.01f), "切り抜いた外に形が残っている");
            Assert.That(Bounds(b).xMin, Is.EqualTo(-51f).Within(0.01f), "残す側まで切られた");
        }

        [Test]
        public void Brush_ClipHalf_WorksInALeaningAndTurnedSpace()
        {
            ShapeBrush b = Begin();
            b.Rotate(30f);
            b.Lean(0.3f);
            Vector2 edge = b.ToOutput(new Vector2(0f, 10f));
            Vector2 along = (b.ToOutput(new Vector2(1f, 10f)) - edge).normalized;
            var normal = new Vector2(-along.y, along.x);
            b.ClipHalf(new Vector2(0f, 10f), Vector2.down);
            b.Rect(0f, 0f, 60f, 60f, Color.white);
            for (int i = 0; i < b.VertexCount; i++)
            {
                Assert.That(Vector2.Dot((Vector2)b.Vertices[i] - edge, normal), Is.LessThanOrEqualTo(1.01f), "傾けた座標で、切り抜く線がずれている");
            }
        }

        [Test]
        public void Brush_Restore_BringsBackTheClipTheMoveAndTheAlpha()
        {
            ShapeBrush b = Begin();
            b.Save();
            b.Move(500f, 0f);
            b.Alpha = 0.2f;
            b.ClipHalf(Vector2.zero, Vector2.left);
            b.Restore();
            b.Rect(0f, 0f, 100f, 100f, Color.white);
            Rect bounds = Bounds(b);
            Assert.That(bounds.center.x, Is.EqualTo(0f).Within(0.01f));
            Assert.That(bounds.width, Is.EqualTo(102f).Within(0.01f));
            Assert.That(b.Colors[0].a, Is.EqualTo(255));
            Assert.Throws<InvalidOperationException>(() => b.Restore(), "Save より多い Restore を見つけない");
        }

        [Test]
        public void Brush_DropsWhatIsOffTheScreen()
        {
            ShapeBrush b = Begin();
            b.Rect(3000f, 0f, 100f, 100f, Color.white);
            b.Rect(0f, -900f, 100f, 100f, Color.white);
            b.Rect(0f, 0f, 100f, 100f, new Color(1f, 1f, 1f, 0f));
            Assert.That(b.VertexCount, Is.Zero, "画面の外・透明の形を貯めた");
        }

        [Test]
        public void Letters_HaveAShapeForEveryCharacterTheyClaim_AndTheTextFitsItsWidth()
        {
            const string Used = "ABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789+-!?.:'& ";
            Assert.That(DecisionAct.CanDraw(Used), Is.True);
            Assert.That(DecisionAct.CanDraw("決着"), Is.False, "字体にない文字を描けると答えた");
            foreach (char letter in Used.Replace(" ", string.Empty))
            {
                ShapeBrush b = Begin();
                b.Letter(letter, 100f, Color.white);
                Assert.That(b.VertexCount, Is.GreaterThan(0), $"「{letter}」の形がない");
                b = Begin();
                b.LetterOutline(letter, 100f, 4f, Color.white);
                Assert.That(b.VertexCount, Is.GreaterThan(0), $"「{letter}」の縁がない");
            }
            ShapeBrush text = Begin();
            text.Text("GET READY", 0f, 0f, 100f, 0.5f, Color.white);
            Assert.That(Bounds(text).width, Is.EqualTo(ShapeBrush.Width("GET READY", 100f)).Within(14f), "文字の幅の計算と、描いた幅が合わない");
            Assert.That(Bounds(text).center.x, Is.EqualTo(0f).Within(8f), "真ん中にそろえた文字がずれている");
        }

        // ---- コンボの褒め言葉 ----

        /// <summary>褒め言葉の段階は、コンボの刃の色が変わる所で 1 つずつ上がり、言葉・長さ・音も一緒に上がる。</summary>
        [Test]
        public void Praise_StepsUpWithTheBladeColour()
        {
            Assert.That(PraiseAct.Words, Is.EqualTo(new[] { "GOOD", "GREAT", "EXCELLENT", "WONDERFUL", "LEGENDARY" }));
            Assert.That(PraiseAct.Words.Length, Is.EqualTo(PraiseAct.Stages));
            Assert.That(PraiseAct.Colors.Length, Is.EqualTo(PraiseAct.Stages));
            Assert.That(PraiseAct.StageOf(2), Is.EqualTo(0));
            Assert.That(PraiseAct.StageOf(200), Is.EqualTo(PraiseAct.Stages - 1));
            for (int stage = 0; stage < PraiseAct.Stages; stage++)
            {
                int from = PraiseAct.CountOf(stage);
                Assert.That(PraiseAct.StageOf(from), Is.EqualTo(stage));
                Assert.That(ComboAct.Tier(from), Is.EqualTo(PraiseAct.Colors[stage]), "刃の色と段階がずれている");
                // 音の番号は、段階の順に並んでいる（ComboHud が PraiseGood + 段階 で選ぶ）。
                Assert.That((SoundId.PraiseGood + stage).ToString().ToUpperInvariant(), Is.EqualTo("PRAISE" + PraiseAct.Words[stage]));
                if (stage > 0)
                {
                    Assert.That(PraiseAct.StageOf(from - 1), Is.EqualTo(stage - 1));
                    Assert.That(ComboAct.Tier(from - 1), Is.Not.EqualTo(ComboAct.Tier(from)), "段階が上がっても色が変わらない");
                    Assert.That(PraiseAct.Hold(stage), Is.GreaterThan(PraiseAct.Hold(stage - 1)), "段階が上がっても長くならない");
                    Assert.That(PraiseAct.Length(stage), Is.GreaterThan(PraiseAct.Length(stage - 1)), "段階が上がっても大きくならない");
                }
            }
        }

        // ---- 全部の演出 ----

        private static IEnumerable<TestCaseData> Acts()
        {
            var logo = new TitleOpening.Placement(new Vector2(0f, 108f), 0.6f);
            foreach (bool flash in new[] { true, false })
            {
                var opening = new TitleOpening();
                yield return Case("TitleOpening" + (flash ? string.Empty : "（点滅なし）"), -1f, TitleOpening.EndAt + 0.5f, (b, t) => opening.Paint(b, Width, t, logo, flash), true);
            }
            var idle = new TitleIdle();
            yield return Case("TitleIdle", 0f, 24f, (b, t) => idle.Paint(b, Width, t, t - 1f, t + 12f, 108f, 440f));
            TitleLogoPainter painter = null;
            ShapeBrush owner = null;
            yield return Case("TitleLogo", 0f, 6f, (b, t) =>
            {
                if (owner != b)
                {
                    owner = b;
                    painter = new TitleLogoPainter(b);
                }
                painter.Paint(t, t * 2f, Color.white, Blue);
            });
            var dive = new DiveCut();
            yield return Case("DiveCut 広がる", 0f, DiveCut.Covered, (b, t) => dive.PaintGrow(b, Width, t, new Vector2(400f, 100f)));
            yield return Case("DiveCut 紙が抜ける", DiveCut.Covered, 1.6f, (b, t) => dive.PaintSheet(b, Width, t, -500f, -150f, Blue), true);
            var cascade = new CascadeCut();
            foreach (int dir in new[] { 1, -1 })
            {
                yield return Case($"CascadeCut {dir}", 0f, CascadeCut.Seconds + 0.02f, (b, t) => cascade.Paint(b, Width, t, new Rect(-700f, 200f, 560f, 72f), dir, "SINGLE", Blue, true), true);
                var gust = new GustCut();
                yield return Case($"GustCut {dir}", 0f, GustCut.Seconds + 0.02f, (b, t) => gust.Paint(b, Width, t, dir, Blue), true);
            }
            var round = new RoundCallAct { Accent = Blue };
            yield return Case("RoundCall", -2.2f, RoundCallAct.GoSeconds + 0.05f, (b, t) => round.Paint(b, Width, -t, 1.85f, 0.92f), true);
            yield return Case("Intro", -0.1f, 1f, (b, t) => IntroAct.Paint(b, Width, t, 0.4f, "SKYLINE NIGHT", Blue, 1f));
            var decision = new DecisionAct();
            foreach (string text in new[] { "FINISH!", "PLAYER 1 WINS!", "CLEAR!" })
            {
                yield return Case("Decision " + text, 0f, 2.1f, (b, t) => decision.PaintFinish(b, Width, t, 2f, text, Blue, text == "CLEAR!"));
            }
            yield return Case("Overtime", 0f, 2.1f, (b, t) => decision.PaintOvertime(b, Width, t, 2f, Blue, t * 2.1));
            var knockout = new KnockoutAct();
            foreach (bool full in new[] { true, false })
            {
                yield return Case($"Knockout {full}", -0.1f, KnockoutAct.Seconds + 0.05f, (b, t) => knockout.Paint(b, Width, new Vector2(Width * 0.5f, 120f), new Vector2(-1f, -0.1f), t, 3, Blue, full), true);
            }
            var super = new SuperAct();
            yield return Case("Super", -0.1f, SuperAct.Seconds + 0.05f, (b, t) => super.Paint(b, Width, new Vector2(-420f, 160f), t, "TAILWIND", Blue, 0.72f, 3), true);
            var combo = new ComboAct();
            foreach (int count in new[] { 2, 4, 7, 12, 105 })
            {
                float linger = PraiseAct.Hold(PraiseAct.StageOf(count));
                yield return Case($"Combo {count}", 0f, 0.8f + linger, (b, t) =>
                {
                    var look = new ComboAct.Look
                    {
                        Left = -Width * 0.5f, Y = 340f, Count = count, Coins = count * 7f, Hitstun = Mathf.Clamp01(1f - t), Age = t, Born = t, Ended = t - 0.8f, Linger = linger, Alpha = 1f,
                    };
                    combo.Paint(b, look);
                    combo.PaintPraise(b, look);
                });
            }
            var result = new ResultAct();
            var rows = new[] { new Rect(1130f, 230f, 640f, 144f), new Rect(1130f, 418f, 640f, 144f), new Rect(1130f, 606f, 640f, 144f) };
            foreach (int page in new[] { 0, 1 })
            {
                yield return Case($"Result {page}", 0f, 3f, (b, t) =>
                {
                    result.Paint(b, Width, new ResultAct.Look
                    {
                        Time = page == 0 ? t : t + 3f, PageTime = t, Page = page, PageStep = 1, Color = Blue, Wall = "WINNER", Hero = new Rect(140f, 108f, 780f, 748f), Rows = rows,
                    });
                    result.PaintHeading(b, Width, t, "RESULT", 110f, 74f, 38f, Color.yellow);
                });
            }
            var appear = new AppearAct();
            foreach (bool rainbow in new[] { false, true })
            {
                yield return Case(rainbow ? "Appear rainbow" : "Appear", -AppearAct.Lead - 0.05f, AppearAct.Seconds + 0.05f,
                    (b, t) => appear.Paint(b, new Vector2(100f, 0f), 58f, t, 3, Blue, rainbow, 1f), true);
            }
            yield return Case("Appear leave", -0.05f, AppearAct.LeaveSeconds + 0.05f, (b, t) => appear.PaintLeave(b, new Vector2(100f, 0f), 58f, t, Blue), true);
            var verdict = new VerdictAct();
            foreach (string text in new[] { "CLEAR!", "FAILED", "OUT" })
            {
                yield return Case("Verdict " + text, -0.05f, 1.15f,
                    (b, t) => verdict.Paint(b, Width, t, 1.1f, new VerdictAct.Look { Text = text, Color = Blue, Clear = text == "CLEAR!", Flash = 1f }), true);
            }
            var respawn = new RespawnAct();
            yield return Case("Respawn", -0.05f, RespawnAct.Seconds + 0.05f, (b, t) => respawn.Paint(b, new Vector2(100f, 0f), 42f, t, 3, Blue), true);
            var cast = new CastAct();
            foreach (float decide in new[] { -1f, 0f })
            {
                yield return Case($"Cast {(decide < 0f ? "変わる" : "決める")}", 0f, 1.5f, (b, t) => cast.Paint(b, Width, new CastAct.Look
                {
                    Name = "STORM RUNNER", Before = "RANDOM", Color = Blue, ColorBefore = Color.red, Since = decide < 0f ? t : t + 2f, Decide = decide < 0f ? -1f : t, Time = t + 9f, Flash = 1f,
                }));
            }
            var gate = new GateAct();
            yield return Case("Gate 閉じる", 0f, 1.5f, (b, t) => gate.Paint(b, Width, Door(t, -1f)));
            yield return Case("Gate 開く", 0f, GateAct.OpenSeconds, (b, t) => gate.Paint(b, Width, Door(t + 1f, t)));
            var pause = new PauseAct();
            yield return Case("Pause", 0f, 1.2f, (b, t) => pause.Paint(b, Width, t, t < 1f ? -1f : t - 1f, Blue), true);
            yield return Case("Dialog", 0f, 0.5f, (b, t) => DialogAct.Paint(b, Width, t, Color.red));
            var time = new TimeResultAct();
            yield return Case("TimeResult", 0f, 2f, (b, t) => time.Paint(b, Width, new TimeResultAct.Look { Time = t, Text = "1:02.35", NewRecord = true, Color = Color.yellow, Flash = 1f }));
            var replay = new ReplayAct();
            foreach (string title in new[] { "FINAL BLOW", "HIGHLIGHT" })
            {
                yield return Case("Replay " + title, -0.05f, 2.4f, (b, t) => replay.Paint(b, Width, new ReplayAct.Look
                {
                    Title = title, Color = Blue, Time = t, Since = t - 1.1f < 0f ? -1f : t - 1.1f, Progress = t / 2.4f, Slow = title == "FINAL BLOW", Flash = 1f,
                }));
            }
            var alert = new AlertAct();
            foreach (AlertAct.Look look in new[]
            {
                new AlertAct.Look { Title = "JACKPOT INCOMING", Accent = Color.white, Rainbow = true, Y = 216f, HitEvery = 0.29f, Hits = 6, Flash = 1f },
                new AlertAct.Look { Title = "PLAYER 1 +1 POINT", Accent = Blue, Y = 108f, Flash = 0f },
            })
            {
                yield return Case("Alert " + look.Title, 0f, 2.6f, (b, t) => alert.Paint(b, Width, t, 2.5f, look), true);
            }
            foreach (float power in new[] { 0.1f, 1f })
            {
                yield return Case($"Hit {power}", 0f, 0.3f + HitAct.Release + 0.05f, (b, t) => HitAct.Paint(b, new Vector2(40f, -60f), 42f, t, 0.3f, new Vector2(1f, 0.6f), power, 5, Blue), true);
            }
            yield return Case("Parry", 0f, HitAct.ParrySeconds + 0.05f, (b, t) => HitAct.PaintParry(b, new Vector2(40f, -60f), 42f, t, Vector2.left, 5, Blue), true);
            foreach (int value in new[] { 1, 3, 20, 100 })
            {
                yield return Case($"コイン {value}", 0f, CoinAct.PickSecondsOf(value) + 0.05f, (b, t) => CoinAct.PaintPick(b, new Vector2(40f, 60f), 42f, t, value, 4), true);
            }
            var coin = new CoinAct();
            foreach (int amount in new[] { 1, 64, 1240 })
            {
                yield return Case($"確定 {amount}", 0f, CoinAct.BankSeconds + 0.05f, (b, t) => coin.PaintBank(b, Width, new Vector2(60f, -20f), new Vector2(120f, 40f), 72f, 42f, t, amount, 4, Blue, 12, 12, Color.red), true);
            }
        }

        [Test]
        public void Bank_WithoutThePlate_DrawsOnlyTheRing()
        {
            // 帯がかかる間は、枚数の札だけを描かない（輪とコインは描く）。
            int full = CountBank(true);
            int ring = CountBank(false);
            Assert.That(ring, Is.GreaterThan(0), "輪まで消えた");
            Assert.That(ring, Is.LessThan(full), "札が消えない");
        }

        private static int CountBank(bool plate)
        {
            ShapeBrush b = Begin();
            new CoinAct().PaintBank(b, Width, new Vector2(60f, -20f), new Vector2(120f, 40f), 72f, 42f, 0.6f, 64, 4, Blue, plate: plate);
            return b.VertexCount;
        }

        private static GateAct.Look Door(float close, float open) => new GateAct.Look { Close = close, Open = open, Time = close, Name = "LAVA CORE", Accent = Color.red, Door = Color.black, Flash = 1f };

        private static TestCaseData Case(string name, float from, float to, Action<ShapeBrush, float> paint, bool endsEmpty = false)
        {
            return new TestCaseData(from, to, paint, endsEmpty).SetName("Act_" + name);
        }

        [TestCaseSource(nameof(Acts))]
        public void Act_PaintsAtEveryTime(float from, float to, Action<ShapeBrush, float> paint, bool endsEmpty)
        {
            const float Step = 1f / 120f;
            int most = 0;
            var brush = new ShapeBrush();
            for (float t = from; t <= to; t += Step)
            {
                Begin(brush);
                Assert.DoesNotThrow(() => paint(brush, t), $"{t:0.000} 秒で描けない");
                Check(brush, t);
                most = Math.Max(most, brush.VertexCount);
            }
            Assert.That(most, Is.GreaterThan(0), "一度も何も描かない");
            Assert.That(most, Is.LessThan(65000), "1 枚の頂点が多すぎる");
            if (endsEmpty)
            {
                Begin(brush);
                paint(brush, to);
                Assert.That(brush.VertexCount, Is.Zero, "終わった後に形が残っている");
            }
        }

        private static void Check(ShapeBrush brush, float t)
        {
            for (int i = 0; i < brush.VertexCount; i++)
            {
                Vector3 p = brush.Vertices[i];
                if (float.IsNaN(p.x) || float.IsNaN(p.y) || Mathf.Abs(p.x) > 20000f || Mathf.Abs(p.y) > 20000f)
                {
                    Assert.Fail($"{t:0.000} 秒の {i} 番目の頂点がおかしい: {p}");
                }
            }
            Assert.That(brush.IndexCount % 3, Is.Zero);
            for (int i = 0; i < brush.IndexCount; i++)
            {
                if (brush.Indices[i] < 0 || brush.Indices[i] >= brush.VertexCount)
                {
                    Assert.Fail($"{t:0.000} 秒の三角形の番号がおかしい");
                }
            }
            Assert.Throws<InvalidOperationException>(() => brush.Restore(), $"{t:0.000} 秒で Save の数だけ Restore していない");
        }

        // ---- 音・ルールと合わせる所 ----

        [Test]
        public void Gate_IsShutAtTheSlam_AndFullyOpenWhenTheActEnds()
        {
            float half = GateAct.Half(Width);
            Assert.That(GateAct.Gap(0f, -1f, half), Is.EqualTo(half).Within(0.01f), "閉じ始めに扉が画面の外にない");
            Assert.That(GateAct.Gap(GateAct.Slam, -1f, half), Is.EqualTo(0f).Within(0.01f), "ぶつかる音の瞬間に閉じていない");
            Assert.That(GateAct.Gap(GateAct.CloseSeconds, -1f, half), Is.EqualTo(0f).Within(0.01f), "閉じ終わりに隙間がある");
            Assert.That(GateAct.Gap(2f, 0f, half), Is.Zero, "錠が外れる前に開いた");
            Assert.That(GateAct.Gap(2f, GateAct.OpenSeconds, half), Is.EqualTo(half).Within(0.01f), "開き終わりに扉が残っている");
        }

        [Test]
        public void Bank_CountsUpToTheExactAmount_AtTheSoundsPeak()
        {
            foreach (int amount in new[] { 1, 5, 64, 999, 1240 })
            {
                int before = 0;
                for (float t = 0f; t < CoinAct.Bank; t += 0.005f)
                {
                    int now = CoinAct.CountAt(amount, t);
                    Assert.That(now, Is.GreaterThanOrEqualTo(before), "数え上げが減った");
                    Assert.That(now, Is.LessThan(amount), "音の山より先に数え終わった");
                    before = now;
                }
                Assert.That(CoinAct.CountAt(amount, CoinAct.Bank), Is.EqualTo(amount), $"{amount} 枚にならない");
            }
        }

        [Test]
        public void Result_RowsStopAtHome_AndTheHeroLandsAtTheImpact()
        {
            Assert.That(ResultAct.HeroScale(ResultAct.Impact), Is.EqualTo(1f).Within(0.12f), "叩きつけの瞬間に 1 位の札が着いていない");
            Assert.That(ResultAct.HeroScale(3f), Is.EqualTo(1f).Within(0.001f));
            Assert.That(ResultAct.HeroAlpha(0f), Is.Zero);
            for (int i = 0; i < 8; i++)
            {
                Assert.That(ResultAct.RowOffset(i, 3f), Is.EqualTo(0f).Within(0.01f), $"{i} 番目の札が元の場所に止まらない");
                Assert.That(ResultAct.RowOffset(i, 0f), Is.GreaterThan(400f), $"{i} 番目の札が初めから見えている");
            }
        }

        [Test]
        public void Replay_BarsBiteInAtTheImpact_AndComeBackToRest()
        {
            Assert.That(ReplayAct.Height(-1f), Is.EqualTo(ReplayAct.Band), "決め手の前から、帯の高さが変わっている");
            Assert.That(ReplayAct.Height(0f), Is.GreaterThan(ReplayAct.Band + 20f), "決め手の瞬間に、帯が食い込まない");
            Assert.That(ReplayAct.Height(0.8f), Is.EqualTo(ReplayAct.Band).Within(1f), "食い込んだ帯が戻らない");
            Assert.That(ReplayAct.TextIn(0f), Is.EqualTo(0f), "帯が来る前から文字が出ている");
            Assert.That(ReplayAct.TextIn(ReplayAct.TextAt + 0.3f), Is.EqualTo(1f).Within(0.001f), "帯の中の文字が出そろわない");
        }

        [Test]
        public void RoundCall_CoversLabelsWhileTheWordsAreRead()
        {
            const float Marks = 1.6f;
            const float Ready = 0.8f;
            // 線が走っている間と、文字が走り去った後は隠さない。
            Assert.That(RoundCallAct.TryGetCover(Width, Marks + 0.05f, Marks, Ready, out _, out _, out _), Is.False, "帯が開く前");
            Assert.That(RoundCallAct.TryGetCover(Width, -0.7f, Marks, Ready, out _, out _, out _), Is.False, "ROLL! が去った後");
            foreach (float before in new[] { 1.2f, 0.9f, 0.6f, 0.3f })
            {
                Assert.That(RoundCallAct.TryGetCover(Width, before, Marks, Ready, out _, out Vector2 half, out float tilt), Is.True, $"始まりの {before} 秒前");
                Assert.That(half.x, Is.GreaterThanOrEqualTo(Width * 0.5f), "帯は画面の幅いっぱい");
                Assert.That(half.y, Is.InRange(110f, 160f), $"始まりの {before} 秒前の帯の高さ");
                Assert.That(Mathf.Abs(tilt), Is.LessThan(8f));
            }
            Assert.That(RoundCallAct.TryGetCover(Width, -0.05f, Marks, Ready, out _, out Vector2 sheet, out _), Is.True, "帯が弾けた瞬間");
            Assert.That(sheet.x, Is.GreaterThanOrEqualTo(Width * 0.5f), "弾けた帯は画面の幅いっぱい");
            Assert.That(sheet.y, Is.GreaterThanOrEqualTo(400f), "弾けた帯の高さ");
            Assert.That(RoundCallAct.TryGetCover(Width, -0.2f, Marks, Ready, out _, out Vector2 roll, out _), Is.True, "ROLL! が出ている間");
            Assert.That(roll.y, Is.GreaterThan(150f), "ROLL! の文字の高さ");
        }

        [Test]
        public void Overtime_CoversLabelsWhileTheBandIsOpen()
        {
            Assert.That(DecisionAct.TryGetOvertimeBand(-0.01f, 1.6f, out _), Is.False, "帯が出る前");
            Assert.That(DecisionAct.TryGetOvertimeBand(0.02f, 1.6f, out float opening), Is.True, "帯が開いている途中");
            Assert.That(DecisionAct.TryGetOvertimeBand(0.8f, 1.6f, out float open), Is.True, "帯が出ている間");
            Assert.That(open, Is.InRange(150f, 180f), "帯の半分の高さ");
            Assert.That(opening, Is.LessThan(open), "開いている途中は、開いた分だけ隠す");
            Assert.That(DecisionAct.TryGetOvertimeBand(1.58f, 1.6f, out _), Is.False, "帯が走り去った後");
        }

        [Test]
        public void Super_CoversLabelsWhileTheBandIsOpen()
        {
            Assert.That(SuperAct.TryGetBand(-0.01f, out _), Is.False, "帯が出る前");
            Assert.That(SuperAct.TryGetBand(0.03f, out float open), Is.True, "帯が走り込む途中");
            Assert.That(open, Is.InRange(50f, 80f), "帯の半分の高さ");
            Assert.That(SuperAct.TryGetBand(0.64f, out float closing), Is.True, "帯が閉じる途中");
            Assert.That(closing, Is.LessThan(open), "閉じる途中は、残っている分だけ隠す");
            Assert.That(SuperAct.TryGetBand(0.7f, out _), Is.False, "帯が閉じた後");
        }

        [Test]
        public void Super_WithoutTheName_StillDrawsTheWindow()
        {
            // 同じ高さにお知らせの帯が出ている間は、技の名前の帯だけを描かない。
            int CountOf(bool name)
            {
                ShapeBrush b = Begin();
                new SuperAct { ShowsName = name }.Paint(b, Width, new Vector2(100f, -200f), 0.24f, "BURST", Blue, 0.6f, 3);
                return b.VertexCount;
            }
            Assert.That(CountOf(false), Is.GreaterThan(0), "窓まで消えた");
            Assert.That(CountOf(false), Is.LessThan(CountOf(true)), "名前の帯が消えない");
        }

        [Test]
        public void Super_FitsLongNamesInTheFreeWidth()
        {
            const string Long = "CASTLE IN THE AIR";
            float normal = SuperAct.NameSizeFor("BURST", Width, 0f);
            Assert.That(SuperAct.NameSizeFor("BURST", Width, 1030f), Is.EqualTo(normal).Within(0.001f), "短い名前まで小さくなる");
            Assert.That(SuperAct.NameSizeFor(Long, Width, 0f), Is.EqualTo(normal).Within(0.001f), "札がない側では、小さくしない");
            float size = SuperAct.NameSizeFor(Long, Width, 1030f);
            Assert.That(size, Is.LessThan(normal), "右上の札に隠れる幅のまま");
            Assert.That(size, Is.GreaterThan(normal * 0.6f), "小さくしすぎ");
            Assert.That(ShapeBrush.Width(Long, size, 0.04f), Is.LessThanOrEqualTo(1030f), "名前が、空けた幅に収まらない");
        }

        [Test]
        public void Knockout_KeepsTheWordInsideTheReplayBars()
        {
            // 下へ落ちた人の「KO!」（最後に描く形）は、リプレイの下の帯の分だけ上がる。
            float LastY(float bars)
            {
                ShapeBrush b = Begin();
                new KnockoutAct { Bars = bars }.Paint(b, Width, new Vector2(0f, -700f), Vector2.up, 0.5f, 3, Blue, false);
                return b.Vertices[b.VertexCount - 1].y;
            }
            Assert.That(LastY(ReplayAct.Band) - LastY(0f), Is.EqualTo(ReplayAct.Band).Within(0.01f));
        }

        [Test]
        public void Appear_TellsHowFarTheFrameReaches()
        {
            // 「100 IN 1」と「NEXT 1」を、枠のすぐ外に置くための長さ（枠と字が重なっていた）。1 段ずつ閉じて、細い輪も消えた時刻で、描いた形と比べる。
            var act = new AppearAct();
            float last = float.MaxValue;
            foreach (float t in new[] { -2.4f, -1.45f, -0.46f })
            {
                foreach (float radius in new[] { 10f, 60f })
                {
                    ShapeBrush b = Begin();
                    act.Paint(b, Vector2.zero, radius, t, 1, Blue, false, 1f);
                    Assert.That(AppearAct.FrameReach(radius, t), Is.EqualTo(Bounds(b).yMax).Within(3f), $"{t} 秒、半径 {radius}");
                }
                Assert.That(AppearAct.FrameReach(60f, t), Is.LessThan(last + 10f), "段が進んだのに、枠が開いている");
                last = AppearAct.FrameReach(60f, t);
            }
            Assert.That(AppearAct.FrameReach(60f, -AppearAct.Lead - 0.01f), Is.EqualTo(0f));
            Assert.That(AppearAct.FrameReach(60f, 0.01f), Is.EqualTo(0f), "現れた後も、枠がある");
        }

        [Test]
        public void Knockout_TellsWhereTheWordCanBeRead()
        {
            var act = new KnockoutAct();
            var at = new Vector2(Width * 0.5f, 120f);
            var inward = new Vector2(-1f, -0.1f);
            Assert.That(act.TryGetWord(Width, at, inward, 0.02f, out _), Is.False, "文字が出る前");
            Assert.That(act.TryGetWord(Width, at, inward, 0.7f, out _), Is.False, "切れて離れ始めた後も、場所を取っている");
            Assert.That(act.TryGetWord(Width, at, inward, 0.5f, out Rect word), Is.True);
            // 描いた文字（最後に描く形）は、その場所の中にある。
            ShapeBrush b = Begin();
            act.Paint(b, Width, at, inward, 0.5f, 3, Blue, false);
            Assert.That(word.Contains(b.Vertices[b.VertexCount - 1]), Is.True);
            Assert.That(word.xMax, Is.LessThan(Width * 0.5f), "画面の外に出ている");
        }

        [Test]
        public void Alert_WordsLandOnTheAlarm()
        {
            Assert.That(AlertAct.LandAt(0, 0.29f), Is.EqualTo(0.31f).Within(0.001f), "1 つ目の単語が警報の 2 打目に合わない");
            Assert.That(AlertAct.LandAt(1, 0.29f), Is.EqualTo(0.6f).Within(0.001f), "2 つ目の単語が警報の 3 打目に合わない");
            Assert.That(AlertAct.Hold(1.5f, 2.5f), Is.EqualTo(1f), "真ん中で説明の文が見えない");
            Assert.That(AlertAct.Hold(2.5f, 2.5f), Is.LessThan(0.2f), "終わりに説明の文が残っている");
        }

        private static ShapeBrush Begin() => Begin(new ShapeBrush());

        private static ShapeBrush Begin(ShapeBrush brush)
        {
            brush.Begin(1f, new Rect(-Width * 0.5f, -540f, Width, 1080f));
            return brush;
        }

        private static Rect Bounds(ShapeBrush b)
        {
            Vector2 min = b.Vertices[0];
            Vector2 max = min;
            for (int i = 1; i < b.VertexCount; i++)
            {
                min = Vector2.Min(min, b.Vertices[i]);
                max = Vector2.Max(max, b.Vertices[i]);
            }
            return new Rect(min, max - min);
        }
    }
}
