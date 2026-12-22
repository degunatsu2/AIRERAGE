using System.Text;

namespace CoinRoutes;

/// <summary>導線のコインの表を C#（Editor/Stages/StageCoins.cs）に書く。</summary>
public static class CodeWriter
{
    public static string Write(IEnumerable<StagePlan> plans)
    {
        var text = new StringBuilder();
        text.Append("using UnityEngine;\n\nnamespace Airerage.Editor\n{\n");
        text.Append("    /// <summary>\n    /// 各ステージのコインの置き場所。tools/coins の道具が、導線の台本（tools/coins/routes）を本物のシミュレーションで動かした軌道から作る\n");
        text.Append("    /// （docs/16 6.32）。手で書き換えない: 台本を直して bash tools/coins/build.sh で作り直す。\n    /// </summary>\n");
        text.Append("    internal static class StageCoins\n    {\n");
        bool first = true;
        foreach (StagePlan plan in plans)
        {
            if (!first)
            {
                text.Append('\n');
            }
            first = false;
            text.Append($"        public static readonly (Vector2, int)[] {plan.Stage.Name.Substring("Stage_".Length)} =\n        {{\n");
            foreach (LineResult line in plan.Lines)
            {
                if (line.Coins.Count == 0)
                {
                    continue;
                }
                text.Append($"            // {line.Name}\n");
                for (int i = 0; i < line.Coins.Count; i += 5)
                {
                    text.Append("            ");
                    text.Append(string.Join(" ", line.Coins.Skip(i).Take(5).Select(c =>
                        $"(new Vector2({StagePlan.F(c.Position.X)}f, {StagePlan.F(c.Position.Y)}f), {c.Value}),")));
                    text.Append('\n');
                }
            }
            text.Append("        };\n");
        }
        text.Append("    }\n}\n");
        return text.ToString();
    }
}
