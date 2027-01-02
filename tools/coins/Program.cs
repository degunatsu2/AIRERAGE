using System.Globalization;
using System.Numerics;
using System.Text;
using Airerage.Core.Economy;
using Airerage.Core.Simulation;
using CoinRoutes;

// 使い方:
//   dotnet run -- plan  <ステージの JSON のフォルダ> <routes のフォルダ> <出力のフォルダ> [ステージ...]   導線を動かしてコインを置き、結果を書き出す
//   dotnet run -- write <同上の 3 つ> <StageCoins.cs>                                                    すべてのステージの C# の表を書き出す
string command = args[0];
string geometry = args[1];
string routes = args[2];
string output = args[3];
Directory.CreateDirectory(output);
var stages = Directory.GetFiles(routes, "Stage_*.txt").Select(Path.GetFileNameWithoutExtension).OrderBy(s => s, StringComparer.Ordinal).ToList();
if (command == "plan" && args.Length > 4)
{
    stages = args.Skip(4).ToList();
}
int problems = 0;
var plans = new List<StagePlan>();
foreach (string stage in stages)
{
    Geometry g = Geometry.Load(Path.Combine(geometry, stage + ".json"));
    var plan = new StagePlan(g, File.ReadAllLines(Path.Combine(routes, stage + ".txt")));
    plan.Run();
    plans.Add(plan);
    problems += plan.Problems.Count;
    Console.WriteLine(plan.Report());
    File.WriteAllText(Path.Combine(output, stage + ".plan.json"), plan.ToJson());
}
if (command == "write")
{
    File.WriteAllText(args[4], CodeWriter.Write(plans));
    Console.WriteLine("wrote " + args[4]);
}
return problems > 0 ? 1 : 0;
