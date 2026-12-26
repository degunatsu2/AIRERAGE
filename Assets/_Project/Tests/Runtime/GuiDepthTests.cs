using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using Airerage.Runtime.Presentation;
using NUnit.Framework;
using UnityEngine;

namespace Airerage.Runtime.Tests
{
    /// <summary>
    /// 重なりの順の書き方の検査。OnGUI の順（GUI.depth）は、描く前の Layout のイベントのときの値で決まる。描かずに返る判定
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

        [Test]
        public void EveryActLayer_HasItsOwnOrder_BehindTheMenus()
        {
            // 同じ順の Canvas が 2 つあると、どちらが手前か決まらない（100 枚のコインの帯の下に、コンボの数字が隠れていた。docs/15 6.80）。
            string root = Path.Combine(Application.dataPath, "_Project/Scripts");
            var users = new Dictionary<string, string>();
            foreach (string file in Directory.GetFiles(root, "*.cs", SearchOption.AllDirectories))
            {
                foreach (Match match in Regex.Matches(File.ReadAllText(file), @"ActLayer\.Create\([^;]*?ActOrder\.(\w+)\)"))
                {
                    string order = match.Groups[1].Value;
                    Assert.That(users.ContainsKey(order), Is.False, $"{Path.GetFileName(file)} と {(users.TryGetValue(order, out string other) ? other : "")} が、同じ順 {order} を使っている");
                    users.Add(order, Path.GetFileName(file));
                }
            }
            Array orders = Enum.GetValues(typeof(ActOrder));
            Assert.That(users.Count, Is.EqualTo(orders.Length), "使っていない順がある");
            foreach (ActOrder order in orders)
            {
                Assert.That(ActLayer.Order + (int)order, Is.LessThan(0), $"{order} が、メニュー（0 以上）より手前に出る");
            }
            Assert.That(ActOrder.Combo, Is.GreaterThan(ActOrder.NoticeBand), "お知らせの帯が、コンボの数字を隠す");
        }
    }
}
