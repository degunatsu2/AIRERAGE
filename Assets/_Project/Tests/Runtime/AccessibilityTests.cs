using System;
using Airerage.Runtime.Presentation;
using Airerage.Runtime.Settings;
using Airerage.Runtime.UI;
using NUnit.Framework;
using UnityEngine;

namespace Airerage.Runtime.Tests
{
    /// <summary>
    /// 遊びやすさの設定（docs/23 6.4。A-5・A-6・A-7・U-8）: 保存と範囲の外の値の直し方、操作の説明の「キー ／ ボタン」の組の入れ替え、
    /// 色覚の補正の色が、色覚のシミュレーション（Machado ほか 2009。重さ 1.0）の下で見分けられる（CIEDE2000 の色差）こと。
    /// </summary>
    public sealed class AccessibilityTests
    {
        [SetUp]
        public void SetUp()
        {
            AccessibilitySettings.DeleteSaved();
        }

        [TearDown]
        public void TearDown()
        {
            AccessibilitySettings.DeleteSaved();
            InputPrompts.LastUsed = PromptDevice.Keyboard;
        }

        [Test]
        public void Defaults_LookLikeBefore()
        {
            AccessibilitySettings settings = AccessibilitySettings.Load();
            Assert.That(settings.ColorVision, Is.EqualTo(ColorVisionMode.Off));
            Assert.That(settings.Shake01, Is.EqualTo(1f));
            Assert.That(settings.Flash01, Is.EqualTo(1f));
            Assert.That(settings.HudScale, Is.EqualTo(1f));
            Assert.That(settings.Prompts, Is.EqualTo(PromptDevice.Auto));
            Color normal = new Color(0.1f, 0.2f, 0.3f);
            Assert.That(ColorVisionPalette.Player(2, normal), Is.EqualTo(normal), "補正しないのに色が変わる");
            Assert.That(ColorVisionPalette.Team(1, normal), Is.EqualTo(normal));
            Assert.That(ColorVisionPalette.Positive(normal), Is.EqualTo(normal));
            Assert.That(TeamColors.Of(1), Is.EqualTo(new Color(0.95f, 0.27f, 0.25f)), "補正しないのにチームの色が変わる");
        }

        [Test]
        public void Save_ReplacesCurrent_AndOutOfRangeValuesAreFixed()
        {
            var settings = new AccessibilitySettings { ColorVision = ColorVisionMode.BlueYellow, Shake = 3, Flash = 0, HudSize = 3, Prompts = PromptDevice.Gamepad };
            settings.Save();
            Assert.That(AccessibilitySettings.Current.HudScale, Is.EqualTo(1.5f).Within(1e-5f));
            Assert.That(HudScale.Act * Screen.height / 1080f, Is.EqualTo(HudScale.Factor).Within(1e-4f), "演出で描く表示とほかの表示の大きさが合わない");
            Assert.That(AccessibilitySettings.Current, Is.Not.SameAs(settings), "保存した後に書き換えると描く処理の値まで変わる");
            settings.Shake = 9;
            Assert.That(AccessibilitySettings.Current.Shake, Is.EqualTo(3));
            Assert.That(ColorVisionPalette.Team(2, Color.white), Is.EqualTo(ColorVisionPalette.TeamFor(ColorVisionMode.BlueYellow, 2).Value));
            Assert.That(TeamColors.Of(2), Is.EqualTo(ColorVisionPalette.TeamFor(ColorVisionMode.BlueYellow, 2).Value), "チームの色に補正が当たらない");

            PlayerPrefs.SetInt("Options.Shake", 99);
            PlayerPrefs.SetInt("Options.HudSize", -4);
            PlayerPrefs.SetInt("Options.ColorVision", 7);
            PlayerPrefs.SetInt("Options.Prompts", 9);
            AccessibilitySettings loaded = AccessibilitySettings.Load();
            Assert.That(loaded.Shake, Is.EqualTo(AccessibilitySettings.MaxLevel));
            Assert.That(loaded.HudSize, Is.EqualTo(0));
            Assert.That(loaded.ColorVision, Is.EqualTo(ColorVisionMode.Off));
            Assert.That(loaded.Prompts, Is.EqualTo(PromptDevice.Auto));
        }

        [TestCase("Enter ／ A: 決定　　Esc ／ B: 戻る", "Enter: 決定　　Esc: 戻る", "A: 決定　　B: 戻る")]
        [TestCase("↑↓: select     Enter / A: OK", "↑↓: select     Enter: OK", "↑↓: select     A: OK")]
        [TestCase("← → ／ LB RB: 見る人", "← →: 見る人", "LB RB: 見る人")]
        [TestCase("M ／ X: 個人戦 ／ チーム対戦", "M: 個人戦 ／ チーム対戦", "X: 個人戦 ／ チーム対戦")]
        [TestCase("F1 / SELECT: CLOSE", "F1: CLOSE", "SELECT: CLOSE")]
        [TestCase("ALL / TEAM", "ALL / TEAM", "ALL / TEAM")]
        [TestCase("MODE: SOLO / TEAM", "MODE: SOLO / TEAM", "MODE: SOLO / TEAM")]
        public void Resolve_KeepsOnlyTheDevicesSide(string text, string keyboard, string gamepad)
        {
            Assert.That(InputPrompts.Resolve(text, PromptDevice.Keyboard), Is.EqualTo(keyboard));
            Assert.That(InputPrompts.Resolve(text, PromptDevice.Gamepad), Is.EqualTo(gamepad));
            Assert.That(InputPrompts.Resolve(text, PromptDevice.Auto), Is.EqualTo(text), "AUTO（機器を決めない）では組のまま");
        }

        [Test]
        public void Active_FollowsTheSetting_ElseTheLastDevice()
        {
            InputPrompts.LastUsed = PromptDevice.Gamepad;
            Assert.That(InputPrompts.Active, Is.EqualTo(PromptDevice.Gamepad));
            Assert.That(InputPrompts.Pick("Q", "LT"), Is.EqualTo("LT"));
            new AccessibilitySettings { Prompts = PromptDevice.Keyboard }.Save();
            Assert.That(InputPrompts.Active, Is.EqualTo(PromptDevice.Keyboard), "BUTTON PROMPTS の KEYBOARD が最後の機器より優先されない");
        }

        // RED-GREEN の人の色: 1 型・2 型の下でどの 2 色も色差 15 以上（今の色は 0.1 と 3.7。普通の見え方でも 15 以上）。
        [TestCase(ColorVisionMode.RedGreen, "protan", 15.0)]
        [TestCase(ColorVisionMode.RedGreen, "deutan", 15.0)]
        [TestCase(ColorVisionMode.RedGreen, "normal", 15.0)]
        [TestCase(ColorVisionMode.BlueYellow, "tritan", 18.0)]
        [TestCase(ColorVisionMode.BlueYellow, "normal", 18.0)]
        public void PlayerPalette_StaysApart(ColorVisionMode mode, string vision, double least)
        {
            var colors = new Color[8];
            for (int i = 0; i < colors.Length; i++)
            {
                colors[i] = ColorVisionPalette.PlayerFor(mode, i).Value;
            }
            Assert.That(LeastDifference(colors, vision), Is.GreaterThanOrEqualTo(least));
        }

        [TestCase(ColorVisionMode.RedGreen, "protan", 24.0)]
        [TestCase(ColorVisionMode.RedGreen, "deutan", 24.0)]
        [TestCase(ColorVisionMode.BlueYellow, "tritan", 30.0)]
        public void TeamPalette_StaysApart(ColorVisionMode mode, string vision, double least)
        {
            var colors = new Color[4];
            for (int team = 1; team <= 4; team++)
            {
                colors[team - 1] = ColorVisionPalette.TeamFor(mode, team).Value;
            }
            Assert.That(LeastDifference(colors, vision), Is.GreaterThanOrEqualTo(least));
            Assert.That(ColorVisionPalette.TeamFor(ColorVisionMode.Off, 1), Is.Null);
        }

        // 補正の前の色が見分けにくいこと（補正の意味がある）も確かめる。
        [Test]
        public void CurrentPlayerColors_AreHardForRedGreen()
        {
            Color[] current =
            {
                new Color(0.95f, 0.55f, 0.2f), new Color(0.25f, 0.45f, 0.95f), new Color(0.3f, 0.8f, 0.35f), new Color(0.9f, 0.3f, 0.75f),
                new Color(0.2f, 0.85f, 0.9f), new Color(0.95f, 0.85f, 0.25f), new Color(0.6f, 0.4f, 0.95f), new Color(0.65f, 0.9f, 0.3f),
            };
            Assert.That(LeastDifference(current, "deutan"), Is.LessThan(5.0));
        }

        private static double LeastDifference(Color[] colors, string vision)
        {
            double least = double.MaxValue;
            for (int i = 0; i < colors.Length; i++)
            {
                for (int j = i + 1; j < colors.Length; j++)
                {
                    least = Math.Min(least, Ciede2000(Lab(Simulate(colors[i], vision)), Lab(Simulate(colors[j], vision))));
                }
            }
            return least;
        }

        // Machado, Oliveira, Fernandes (2009) の重さ 1.0 の行列（線形の RGB）。
        private static double[] Simulate(Color color, string vision)
        {
            double[] c = { color.r, color.g, color.b };
            double[,] m;
            switch (vision)
            {
                case "protan":
                    m = new[,] { { 0.152286, 1.052583, -0.204868 }, { 0.114503, 0.786281, 0.099216 }, { -0.003882, -0.048116, 1.051998 } };
                    break;
                case "deutan":
                    m = new[,] { { 0.367322, 0.860646, -0.227968 }, { 0.280085, 0.672501, 0.047413 }, { -0.011820, 0.042940, 0.968881 } };
                    break;
                case "tritan":
                    m = new[,] { { 1.255528, -0.076749, -0.178779 }, { -0.078411, 0.930809, 0.147602 }, { 0.004733, 0.691367, 0.303900 } };
                    break;
                default:
                    return c;
            }
            double[] lin = { ToLinear(c[0]), ToLinear(c[1]), ToLinear(c[2]) };
            var result = new double[3];
            for (int r = 0; r < 3; r++)
            {
                double v = m[r, 0] * lin[0] + m[r, 1] * lin[1] + m[r, 2] * lin[2];
                result[r] = ToSrgb(Math.Max(0.0, Math.Min(1.0, v)));
            }
            return result;
        }

        private static double ToLinear(double c)
        {
            return c <= 0.04045 ? c / 12.92 : Math.Pow((c + 0.055) / 1.055, 2.4);
        }

        private static double ToSrgb(double c)
        {
            return c <= 0.0031308 ? c * 12.92 : 1.055 * Math.Pow(c, 1.0 / 2.4) - 0.055;
        }

        private static double[] Lab(double[] srgb)
        {
            double r = ToLinear(srgb[0]);
            double g = ToLinear(srgb[1]);
            double b = ToLinear(srgb[2]);
            double x = (0.4124 * r + 0.3576 * g + 0.1805 * b) / 0.95047;
            double y = 0.2126 * r + 0.7152 * g + 0.0722 * b;
            double z = (0.0193 * r + 0.1192 * g + 0.9505 * b) / 1.08883;
            double fx = F(x);
            double fy = F(y);
            double fz = F(z);
            return new[] { 116.0 * fy - 16.0, 500.0 * (fx - fy), 200.0 * (fy - fz) };
        }

        private static double F(double t)
        {
            return t > 0.008856 ? Math.Pow(t, 1.0 / 3.0) : 7.787 * t + 16.0 / 116.0;
        }

        // CIEDE2000（Sharma ほか 2005 の式）。
        private static double Ciede2000(double[] lab1, double[] lab2)
        {
            double c1 = Math.Sqrt(lab1[1] * lab1[1] + lab1[2] * lab1[2]);
            double c2 = Math.Sqrt(lab2[1] * lab2[1] + lab2[2] * lab2[2]);
            double cBar = (c1 + c2) / 2.0;
            double g = 0.5 * (1.0 - Math.Sqrt(Math.Pow(cBar, 7) / (Math.Pow(cBar, 7) + Math.Pow(25.0, 7))));
            double a1 = (1.0 + g) * lab1[1];
            double a2 = (1.0 + g) * lab2[1];
            double c1p = Math.Sqrt(a1 * a1 + lab1[2] * lab1[2]);
            double c2p = Math.Sqrt(a2 * a2 + lab2[2] * lab2[2]);
            double h1 = Hue(lab1[2], a1);
            double h2 = Hue(lab2[2], a2);
            double dL = lab2[0] - lab1[0];
            double dC = c2p - c1p;
            double dh = 0.0;
            if (c1p * c2p != 0.0)
            {
                dh = h2 - h1;
                if (dh > 180.0)
                {
                    dh -= 360.0;
                }
                else if (dh < -180.0)
                {
                    dh += 360.0;
                }
            }
            double dH = 2.0 * Math.Sqrt(c1p * c2p) * Math.Sin(Radians(dh / 2.0));
            double lBar = (lab1[0] + lab2[0]) / 2.0;
            double cBarP = (c1p + c2p) / 2.0;
            double hBar = h1 + h2;
            if (c1p * c2p != 0.0)
            {
                hBar = Math.Abs(h1 - h2) > 180.0 ? (h1 + h2 < 360.0 ? (h1 + h2 + 360.0) / 2.0 : (h1 + h2 - 360.0) / 2.0) : (h1 + h2) / 2.0;
            }
            double t = 1.0 - 0.17 * Math.Cos(Radians(hBar - 30.0)) + 0.24 * Math.Cos(Radians(2.0 * hBar)) + 0.32 * Math.Cos(Radians(3.0 * hBar + 6.0))
                - 0.20 * Math.Cos(Radians(4.0 * hBar - 63.0));
            double sl = 1.0 + 0.015 * (lBar - 50.0) * (lBar - 50.0) / Math.Sqrt(20.0 + (lBar - 50.0) * (lBar - 50.0));
            double sc = 1.0 + 0.045 * cBarP;
            double sh = 1.0 + 0.015 * cBarP * t;
            double dTheta = 30.0 * Math.Exp(-Math.Pow((hBar - 275.0) / 25.0, 2.0));
            double rc = 2.0 * Math.Sqrt(Math.Pow(cBarP, 7) / (Math.Pow(cBarP, 7) + Math.Pow(25.0, 7)));
            double rt = -Math.Sin(Radians(2.0 * dTheta)) * rc;
            return Math.Sqrt(Math.Pow(dL / sl, 2) + Math.Pow(dC / sc, 2) + Math.Pow(dH / sh, 2) + rt * (dC / sc) * (dH / sh));
        }

        private static double Hue(double b, double a)
        {
            double h = Math.Atan2(b, a) * 180.0 / Math.PI;
            return h < 0.0 ? h + 360.0 : h;
        }

        private static double Radians(double degrees)
        {
            return degrees * Math.PI / 180.0;
        }
    }
}
