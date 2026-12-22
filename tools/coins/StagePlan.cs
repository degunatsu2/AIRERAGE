using System.Globalization;
using System.Numerics;
using System.Text;
using Airerage.Core.Economy;
using Airerage.Core.Movement;
using Airerage.Core.Input;
using Airerage.Core.Simulation;

namespace CoinRoutes;

/// <summary>1 枚のコイン（どの導線の、何番目か）。</summary>
public sealed record Placed(Vector2 Position, int Value, string Line);

/// <summary>1 本の導線を動かした結果。</summary>
public sealed class LineResult
{
    public string Name;
    public string Script;
    public List<Vector2> Path = new();
    public List<Placed> Coins = new();
    public string Note = string.Empty;
    public Vector2 End;
    public Vector2 EndVelocity;
    public bool EndGrounded;

    /// <summary>操作ごとの終わりの位置と速さ（台本を書くときの手がかり）。</summary>
    public List<string> Trace = new();
}

/// <summary>
/// 1 ステージの導線の台本（routes/Stage_*.txt）を、本物のシミュレーションで動かし、軌道の上にコインを等間隔に並べる。
/// 書き方は README.md。
/// </summary>
public sealed class StagePlan
{
    public const float CoinHalf = 0.32f;
    public const float MinimumSpacing = 1.45f;
    public const float BankClearance = 1.9f;
    private const float SideMargin = 6f;

    public readonly Geometry Stage;
    public readonly List<LineResult> Lines = new();
    public readonly List<string> Problems = new();
    private readonly string[] _source;
    private bool _mirror;
    private float _mirrorX;

    public StagePlan(Geometry stage, string[] source)
    {
        Stage = stage;
        _source = source;
    }

    public IEnumerable<Placed> Coins => Lines.SelectMany(l => l.Coins);

    public void Run()
    {
        string name = null;
        foreach (string raw in _source)
        {
            string text = raw.Split('#')[0].Trim();
            if (text.Length == 0)
            {
                continue;
            }
            string[] parts = text.Split((char[])null, 2, StringSplitOptions.RemoveEmptyEntries);
            string rest = parts.Length > 1 ? parts[1].Trim() : string.Empty;
            switch (parts[0])
            {
                case "mirror":
                    _mirror = rest != "off";
                    _mirrorX = rest.Length > 0 && rest != "off" && rest != "on" ? Number(rest) : 0f;
                    break;
                case "line":
                    name = rest;
                    break;
                case "run":
                    Add(Simulate(name, rest), _mirror);
                    break;
                case "row":
                    Add(Row(name, rest), _mirror);
                    break;
                default:
                    Problems.Add($"分からない行: {raw}");
                    break;
            }
        }
        Check();
    }

    private void Add(LineResult line, bool mirror)
    {
        Lines.Add(line);
        if (!mirror)
        {
            return;
        }
        Vector2 Flip(Vector2 p) => new(2f * _mirrorX - p.X, p.Y);
        Lines.Add(new LineResult
        {
            Name = line.Name + "（反対側）", Script = line.Script, Path = line.Path.Select(Flip).ToList(),
            // 中央の線の上のコインは 1 枚だけ。
            Coins = line.Coins.Where(c => MathF.Abs(c.Position.X - _mirrorX) > 0.65f)
                .Select(c => c with { Position = Flip(c.Position), Line = c.Line + "（反対側）" }).ToList(),
            End = Flip(line.End), EndVelocity = new Vector2(-line.EndVelocity.X, line.EndVelocity.Y), EndGrounded = line.EndGrounded,
        });
    }

    // row x,y x,y ... | コイン   （折れ線の上に等間隔。動きのない所に使う）
    private LineResult Row(string name, string rest)
    {
        string[] halves = rest.Split('|');
        var points = halves[0].Split((char[])null, StringSplitOptions.RemoveEmptyEntries).Select(Point).ToList();
        var line = new LineResult { Name = name, Script = "row", Path = points, End = points[^1] };
        Sample(line, points, halves[1]);
        return line;
    }

    // run x,y[,vx,vy] 操作... | コイン   操作は README.md。
    private LineResult Simulate(string name, string rest)
    {
        string[] halves = rest.Split('|');
        string[] tokens = halves[0].Split((char[])null, StringSplitOptions.RemoveEmptyEntries);
        float[] start = tokens[0].Split(',').Select(Number).ToArray();
        var line = new LineResult { Name = name, Script = string.Join(" ", tokens.Skip(1)) };
        SimWorld world = Stage.NewWorld(new Vector3(start[0], start[1], 0f));
        if (start.Length > 2)
        {
            CharacterState moving = world.GetState(0);
            moving.Velocity = new Vector3(start[2], start.Length > 3 ? start[3] : 0f, 0f);
            world.SetState(0, moving);
        }
        bool record = true;
        var recorded = new List<Vector2> { new(start[0], start[1]) };
        bool dead = false;
        var inputs = new PlayerInput[1];
        // 足場の上から始めるなら、着地させてから（空中から始めると、最初のジャンプが空中ジャンプになる）。
        for (int t = 0; start.Length == 2 && t < 20 && !world.GetState(0).Grounded; t++)
        {
            world.Step(inputs);
        }
        foreach (string token in tokens.Skip(1))
        {
            if (token == "(")
            {
                // ここからの軌道に並べる。
                recorded.Clear();
                recorded.Add(Of(world));
                continue;
            }
            if (token == ")")
            {
                record = false;
                continue;
            }
            if (dead)
            {
                break;
            }
            Step step = Step.Parse(token);
            step.Stage = Stage;
            bool fired = false;
            for (int t = 0; t < step.Limit; t++)
            {
                CharacterState before = world.GetState(0);
                inputs[0] = step.Input(before, world.GetConfig(0).Wire.MaxLength);
                world.Step(inputs);
                CharacterState after = world.GetState(0);
                if (step.Wire && after.Wire.IsPulling)
                {
                    fired = true;
                }
                if (after.Combat.IsWaitingToRespawn)
                {
                    Problems.Add($"{name}: 撃破される位置に出た（{Text(line.Path[^1])}、{token}）");
                    dead = true;
                    break;
                }
                line.Path.Add(Of(world));
                if (record)
                {
                    recorded.Add(Of(world));
                }
                if (step.Done(before, after))
                {
                    break;
                }
            }
            if (dead)
            {
                break;
            }
            CharacterState at = world.GetState(0);
            line.Trace.Add($"{token}→{Text(Of(world))} v{Text(new Vector2(at.Velocity.X, at.Velocity.Y))}{(at.Grounded ? " 地" : string.Empty)}");
            if (step.Wire && !fired)
            {
                Problems.Add($"{name}: ワイヤーがつながらない（{token}、位置 {Text(line.Path[^1])}）");
            }
        }
        CharacterState last = world.GetState(0);
        line.End = new Vector2(last.Position.X, last.Position.Y);
        line.EndVelocity = new Vector2(last.Velocity.X, last.Velocity.Y);
        line.EndGrounded = last.Grounded;
        if (halves.Length > 1)
        {
            Sample(line, recorded, halves[1]);
        }
        return line;
    }

    private static Vector2 Of(SimWorld world)
    {
        Vector3 p = world.GetState(0).Position;
        return new Vector2(p.X, p.Y);
    }

    // 折れ線の上に、道のりで等間隔に並べる。書き方: 「間隔 3@x,y R@x,y -@x,y」。間隔（m。道のりを割り切る近い値に直す）で 1 枚を並べ、
    // その点にいちばん近いコインを 3 枚・赤（20 枚）に替える・取り除く。前の導線や拠点と重なる 1 枚は置かない。
    private void Sample(LineResult line, List<Vector2> path, string coins)
    {
        string[] parts = coins.Split((char[])null, StringSplitOptions.RemoveEmptyEntries);
        var lengths = new List<float> { 0f };
        for (int i = 1; i < path.Count; i++)
        {
            lengths.Add(lengths[^1] + Vector2.Distance(path[i - 1], path[i]));
        }
        float total = lengths[^1];
        int count = Math.Max(2, (int)MathF.Round(total / Number(parts[0])) + 1);
        float gap = total / (count - 1);
        var positions = new List<Vector2>();
        var values = new List<int>();
        for (int c = 0; c < count; c++)
        {
            float at = gap * c;
            int i = 1;
            while (i < path.Count - 1 && lengths[i] < at)
            {
                i++;
            }
            float span = i < lengths.Count ? lengths[i] - lengths[i - 1] : 0f;
            Vector2 p = path.Count == 1 ? path[0] : Vector2.Lerp(path[i - 1], path[i], span > 1e-5f ? Math.Clamp((at - lengths[i - 1]) / span, 0f, 1f) : 0f);
            positions.Add(new Vector2(MathF.Round(p.X, 1), MathF.Round(p.Y, 1)));
            values.Add(1);
        }
        foreach (string mark in parts.Skip(1))
        {
            Vector2 near = Point(mark.Substring(2));
            int best = 0;
            for (int i = 1; i < positions.Count; i++)
            {
                if (Vector2.Distance(positions[i], near) < Vector2.Distance(positions[best], near))
                {
                    best = i;
                }
            }
            if (Vector2.Distance(positions[best], near) > 2.5f)
            {
                Problems.Add($"{line.Name}: {mark} の近くにコインがない（いちばん近いのは {Text(positions[best])}）");
            }
            values[best] = mark[0] switch { '3' => 3, 'R' => 20, '-' => 0, _ => throw new FormatException($"コインの書き方が違う: {mark}") };
        }
        // 重い順に置く（1 枚が後から赤を押しのけない）。
        int dropped = 0;
        var placed = new List<(int Index, Placed Coin)>();
        foreach (int i in Enumerable.Range(0, positions.Count).OrderByDescending(i => values[i]).ThenBy(i => i))
        {
            if (values[i] == 0)
            {
                continue;
            }
            if (values[i] == 1 && (Blocked(positions[i]) || placed.Any(p => Vector2.Distance(p.Coin.Position, positions[i]) < MinimumSpacing)))
            {
                dropped++;
                continue;
            }
            placed.Add((i, new Placed(positions[i], values[i], line.Name)));
        }
        line.Coins = placed.OrderBy(p => p.Index).Select(p => p.Coin).ToList();
        line.Note = $"道のり {total:0.0}m 間隔 {gap:0.00}m {line.Coins.Count} 個{(dropped > 0 ? $"（重なる {dropped} 個は置かない）" : string.Empty)}";
    }

    private bool Blocked(Vector2 p)
    {
        return Coins.Any(c => Vector2.Distance(c.Position, p) < MinimumSpacing)
            || (_mirror && MathF.Abs(p.X - _mirrorX) < 0.7f && MathF.Abs(p.X - _mirrorX) > 0.15f)
            || Stage.Banks.Any(b => Vector2.Distance(b.Position, p) < BankClearance)
            || !InsideSides(p)
            || !Stage.Bounds.Contains(new Vector3(p, 0f))
            || Stage.Terrain.IsOverlapping(new Vector3(p, 0f), new Vector3(CoinHalf, CoinHalf, CoinHalf));
    }

    // 左右の撃破の線から 6m 以上離す（StageLayoutTests と同じ条件）。
    private bool InsideSides(Vector2 p)
    {
        return p.X - Stage.Bounds.MinX >= SideMargin && Stage.Bounds.MaxX - p.X >= SideMargin;
    }

    private void Check()
    {
        var all = Coins.ToList();
        for (int i = 0; i < all.Count; i++)
        {
            Placed c = all[i];
            var center = new Vector3(c.Position, 0f);
            if (!InsideSides(c.Position))
            {
                Problems.Add($"{c.Line}: コイン {Text(c.Position)} が左右の撃破の線に近い");
            }
            if (!Stage.Bounds.Contains(center))
            {
                Problems.Add($"{c.Line}: コイン {Text(c.Position)} がステージの外");
            }
            if (Stage.Terrain.IsOverlapping(center, new Vector3(CoinHalf, CoinHalf, CoinHalf)))
            {
                Problems.Add($"{c.Line}: コイン {Text(c.Position)} が地形に埋まる");
            }
            foreach (BankSpot bank in Stage.Banks)
            {
                if (Vector2.Distance(bank.Position, c.Position) < BankClearance)
                {
                    Problems.Add($"{c.Line}: コイン {Text(c.Position)} が拠点 {Text(bank.Position)} の中");
                }
            }
            for (int j = i + 1; j < all.Count; j++)
            {
                float d = Vector2.Distance(all[j].Position, c.Position);
                if (d < MinimumSpacing)
                {
                    Problems.Add($"{c.Line}: コイン {Text(c.Position)} と {all[j].Line} {Text(all[j].Position)} が近い（{d:0.00}m）");
                }
            }
        }
    }

    public string Report()
    {
        var text = new StringBuilder();
        var coins = Coins.ToList();
        text.AppendLine($"== {Stage.Name}: コイン {coins.Count} 個・合計 {coins.Sum(c => c.Value)} 枚（1 枚 {coins.Count(c => c.Value == 1)}・3 枚 {coins.Count(c => c.Value == 3)}・赤 {coins.Count(c => c.Value == 20)}）。前は {Stage.Coins.Count(c => c.Kind == CoinSpawnKind.Regular)} 個・{Stage.Coins.Where(c => c.Kind == CoinSpawnKind.Regular).Sum(c => c.Value)} 枚");
        foreach (LineResult line in Lines.Where(l => !l.Name.EndsWith("（反対側）")))
        {
            text.AppendLine($"  {line.Name}: {line.Note}、終わり {Text(line.End)} 速さ {Text(line.EndVelocity)}{(line.EndGrounded ? " 着地" : string.Empty)}");
            if (line.Trace.Count > 0)
            {
                text.AppendLine("      " + string.Join("  ", line.Trace));
            }
        }
        foreach (string problem in Problems.Distinct())
        {
            text.AppendLine("  ! " + problem);
        }
        return text.ToString();
    }

    public string ToJson()
    {
        string P(Vector2 p) => $"[{F(p.X)},{F(p.Y)}]";
        var lines = Lines.Select(l => "{\"name\":\"" + l.Name + "\",\"path\":[" + string.Join(",", l.Path.Select(P)) + "],\"coins\":["
            + string.Join(",", l.Coins.Select(c => $"[{F(c.Position.X)},{F(c.Position.Y)},{c.Value}]")) + "]}");
        return "{\"lines\":[" + string.Join(",\n", lines) + "]}";
    }

    internal static string F(float v) => v.ToString("0.###", CultureInfo.InvariantCulture);

    internal static string Text(Vector2 p) => $"({F(MathF.Round(p.X, 1))}, {F(MathF.Round(p.Y, 1))})";

    internal static float Number(string s) => float.Parse(s, CultureInfo.InvariantCulture);

    internal static Vector2 Point(string s)
    {
        float[] v = s.Split(',').Select(Number).ToArray();
        return new Vector2(v[0], v[1]);
    }
}
