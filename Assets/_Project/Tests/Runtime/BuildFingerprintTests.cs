using System.IO;
using Airerage.Runtime.Flow;
using NUnit.Framework;
using UnityEngine;

namespace Airerage.Runtime.Tests
{
    /// <summary>ビルドのシミュレーションの版の指紋（docs/23 T10-1）。</summary>
    public sealed class BuildFingerprintTests
    {
        private string _root;

        [SetUp]
        public void SetUp()
        {
            _root = Path.Combine(Path.GetTempPath(), "airerage-fingerprint-" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(Path.Combine(_root, "Core", "Match"));
            Directory.CreateDirectory(Path.Combine(_root, "Runtime", "UI"));
            File.WriteAllText(Path.Combine(_root, "Core", "A.cs"), "class A {}\n");
            File.WriteAllText(Path.Combine(_root, "Core", "Match", "B.cs"), "class B {}\n");
            File.WriteAllText(Path.Combine(_root, "Runtime", "UI", "Menu.cs"), "class Menu {}\n");
        }

        [TearDown]
        public void TearDown()
        {
            Directory.Delete(_root, true);
        }

        [Test]
        public void Compute_IsStable_IgnoresLineEndingsAndUi_ButSeesSimulationCode()
        {
            string first = BuildFingerprint.Compute(_root);
            Assert.That(first, Has.Length.EqualTo(BuildFingerprint.Length));
            Assert.That(BuildFingerprint.Compute(_root), Is.EqualTo(first), "同じソースなら同じ指紋");

            // Windows の checkout の改行（CRLF）と BOM では変わらない。
            File.WriteAllText(Path.Combine(_root, "Core", "A.cs"), "﻿class A {}\r\n");
            Assert.That(BuildFingerprint.Compute(_root), Is.EqualTo(first), "改行と BOM で変わった");

            // 試合の結果に関わらない画面のコードは入れない。
            File.WriteAllText(Path.Combine(_root, "Runtime", "UI", "Menu.cs"), "class Menu { int x; }\n");
            Assert.That(BuildFingerprint.Compute(_root), Is.EqualTo(first), "画面のコードで変わった");

            // シミュレーションのコードが 1 文字でも違えば変わる。ファイルの名前が変わっても変わる。
            File.WriteAllText(Path.Combine(_root, "Core", "Match", "B.cs"), "class B { }\n");
            string changed = BuildFingerprint.Compute(_root);
            Assert.That(changed, Is.Not.EqualTo(first));
            File.Move(Path.Combine(_root, "Core", "Match", "B.cs"), Path.Combine(_root, "Core", "Match", "C.cs"));
            Assert.That(BuildFingerprint.Compute(_root), Is.Not.EqualTo(changed));
        }

        [Test]
        public void Value_InTheEditor_IsTheProjectsSources()
        {
            Assert.That(BuildFingerprint.Value, Is.EqualTo(BuildFingerprint.Compute(Path.Combine(Application.dataPath, "_Project", "Scripts"))));
            Assert.That(BuildFingerprint.Short(BuildFingerprint.Value), Has.Length.EqualTo(8));
        }
    }
}
