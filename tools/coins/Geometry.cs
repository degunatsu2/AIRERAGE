using System.Collections;
using System.Numerics;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text.Json;
using Airerage.Core.Economy;
using Airerage.Core.Match;
using Airerage.Core.Physics;
using Airerage.Core.Simulation;

namespace CoinRoutes;

/// <summary>Unity が書き出したステージ（Editor の StageGeometryExport）を読み、Core の型へ戻す。</summary>
public sealed class Geometry
{
    public string Name;
    public BoxTerrain Terrain = new();
    public StageBounds Bounds;
    public List<StageZone> Zones;
    public List<StagePlatform> Platforms;
    public List<CoinSpawnPoint> Coins;
    public List<BankSpot> Banks;
    public List<Vector3> Spawns;
    public List<Vector2> Anchors = new();

    public static Geometry Load(string path)
    {
        using JsonDocument json = JsonDocument.Parse(File.ReadAllText(path));
        JsonElement root = json.RootElement;
        var g = new Geometry { Name = Path.GetFileNameWithoutExtension(path) };
        foreach (BoxTerrain.Box b in (List<BoxTerrain.Box>)Read(root.GetProperty("Boxes"), typeof(List<BoxTerrain.Box>)))
        {
            g.Terrain.AddBox(b.Min.X, b.Min.Y, b.Max.X, b.Max.Y, b.Attachable, 0, b.Step);
        }
        var anchors = (List<Vector3>)Read(root.GetProperty("Anchors"), typeof(List<Vector3>));
        var radii = (List<float>)Read(root.GetProperty("Radii"), typeof(List<float>));
        for (int i = 0; i < anchors.Count; i++)
        {
            g.Terrain.AddAnchor(anchors[i].X, anchors[i].Y, radii[i]);
            g.Anchors.Add(new Vector2(anchors[i].X, anchors[i].Y));
        }
        g.Bounds = (StageBounds)Read(root.GetProperty("Bounds"), typeof(StageBounds));
        g.Zones = (List<StageZone>)Read(root.GetProperty("Zones"), typeof(List<StageZone>));
        g.Platforms = (List<StagePlatform>)Read(root.GetProperty("Platforms"), typeof(List<StagePlatform>));
        g.Coins = (List<CoinSpawnPoint>)Read(root.GetProperty("Coins"), typeof(List<CoinSpawnPoint>));
        g.Banks = (List<BankSpot>)Read(root.GetProperty("Banks"), typeof(List<BankSpot>));
        g.Spawns = (List<Vector3>)Read(root.GetProperty("Spawns"), typeof(List<Vector3>));
        return g;
    }

    /// <summary>このステージの新しいシミュレーション（危険と仕掛けは入れない。導線は、危険のない時の動きで作る）。</summary>
    public SimWorld NewWorld(Vector3 position)
    {
        // 吹いたりやんだりするギミックも除く（いつ跳んでも同じ軌道になる所にだけ並べる）。
        List<StageZone> zones = StageHazardRules.Keep(Zones, false).Where(z => z.Timing.Period == 0 || z.Timing.ActiveTicks >= z.Timing.Period).ToList();
        var world = new SimWorld(Terrain, Bounds, zones, null, null, null, Platforms);
        world.AddCharacter(new CharacterConfig(), position, 1);
        return world;
    }

    private static object Read(JsonElement e, Type type)
    {
        if (e.ValueKind == JsonValueKind.Null)
        {
            return null;
        }
        Type inner = Nullable.GetUnderlyingType(type);
        if (inner != null)
        {
            return Read(e, inner);
        }
        if (type == typeof(float)) { return e.GetSingle(); }
        if (type == typeof(bool)) { return e.GetBoolean(); }
        if (type == typeof(string)) { return e.GetString(); }
        if (type.IsEnum) { return Enum.ToObject(type, e.GetInt64()); }
        if (type.IsPrimitive) { return Convert.ChangeType(e.GetDouble(), type); }
        if (type.IsArray)
        {
            Type item = type.GetElementType();
            var array = Array.CreateInstance(item, e.GetArrayLength());
            int i = 0;
            foreach (JsonElement child in e.EnumerateArray())
            {
                array.SetValue(Read(child, item), i++);
            }
            return array;
        }
        if (type.IsGenericType && typeof(IList).IsAssignableFrom(type))
        {
            var list = (IList)Activator.CreateInstance(type);
            foreach (JsonElement child in e.EnumerateArray())
            {
                list.Add(Read(child, type.GetGenericArguments()[0]));
            }
            return list;
        }
        object value = RuntimeHelpers.GetUninitializedObject(type);
        for (Type t = type; t != null && t != typeof(object) && t != typeof(ValueType); t = t.BaseType)
        {
            foreach (FieldInfo field in t.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
            {
                // Vector2・Vector3 の成分は Unity では x, y, z、Core（System.Numerics）では X, Y, Z。
                if (e.TryGetProperty(field.Name, out JsonElement child) || e.TryGetProperty(field.Name.ToLowerInvariant(), out child))
                {
                    field.SetValue(value, Read(child, field.FieldType));
                }
            }
        }
        return value;
    }
}
