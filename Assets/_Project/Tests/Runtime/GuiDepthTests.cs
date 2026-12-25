using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEngine;

namespace Airerage.Runtime.Tests
{
    /// <summary>
    /// OnGUI の重なりの順（GUI.depth）の書き方の検査。順番は、描く前の Layout のイベントのときの値で決まる。描かずに返る判定
    /// （EventType.Repaint）の後で入れると効かず、結果の画面の後ろに実績の知らせが隠れた（ユーザーの指摘、2026-12-25。docs/15 6.79）。
    /// </summary>
    public sealed class GuiDepthTests
    {
        [Test]
        public void DepthIsSet_BeforeReturningOnOtherEvents()
        {
            string root = Path.Combine(Application.dataPath, "_Project/Scripts/Runtime");
            var wrong = new List<string>();
            int found = 0;
            foreach (string file in Directory.GetFiles(root, "*.cs", SearchOption.AllDirectories))
            {
                string source = File.ReadAllText(file);
                int start = source.IndexOf("void OnGUI()", System.StringComparison.Ordinal);
                int depth = start < 0 ? -1 : source.IndexOf("GUI.depth =", start, System.StringComparison.Ordinal);
                if (depth < 0)
                {
                    continue;
                }
                found++;
                int repaint = source.IndexOf("EventType.Repaint", start, System.StringComparison.Ordinal);
                if (repaint >= 0 && repaint < depth)
                {
                    wrong.Add(Path.GetFileName(file));
                }
            }
            Assert.That(found, Is.GreaterThanOrEqualTo(4), "前提: 重なりの順を決めている部品が見つからない");
            Assert.That(wrong, Is.Empty, "GUI.depth を、EventType.Repaint の判定より後で入れている（重なりの順が効かない）");
        }
    }
}
