using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text;
using Airerage.Core.Economy;
using Airerage.Core.Physics;
using Airerage.Core.Simulation;
using Airerage.Runtime.Simulation;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Airerage.Editor
{
    /// <summary>
    /// ステージの当たり・ギミック・動く足場・コイン・拠点を JSON に書き出す（Logs/StageGeometry/）。Unity の外の道具 tools/coins（コインの導線を
    /// 本物のシミュレーションの軌道から作る。docs/16 6.32）が読む。中身は Core の型のフィールドをそのまま書くので、型に項目が増えても直さなくてよい。
    /// </summary>
    public static class StageGeometryExport
    {
        public const string Folder = "Logs/StageGeometry";

        /// <summary>すべてのステージを書き出す（バッチモードの入口）。</summary>
        public static void Export()
        {
            Directory.CreateDirectory(Folder);
            foreach (string path in Directory.GetFiles("Assets/_Project/Scenes/Stages", "*.unity"))
            {
                Scene scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
                Physics.SyncTransforms();
                var errors = new List<string>();
                BoxTerrain terrain = SceneTerrainBuilder.Build(1 << 0, errors);
                var stage = new Dictionary<string, object>
                {
                    { "Boxes", terrain.Boxes }, { "Anchors", terrain.AnchorPoints }, { "Radii", terrain.AnchorRadii },
                    { "Bounds", KnockoutBounds.Find(errors) }, { "Zones", StageZoneAuthoring.Collect(errors) },
                    { "Platforms", StagePlatformAuthoring.Collect(errors) }, { "Coins", CoinSpawnAuthoring.Collect(errors) },
                    { "Banks", BankSpotAuthoring.Collect(errors) },
                };
                var spawns = new List<Vector3>();
                foreach (Vector3 spawn in SpawnPointAuthoring.Collect())
                {
                    spawns.Add(spawn);
                }
                stage["Spawns"] = spawns;
                var text = new StringBuilder();
                Write(text, stage);
                File.WriteAllText(Path.Combine(Folder, scene.name + ".json"), text.ToString());
                foreach (string error in errors)
                {
                    Debug.LogWarning($"StageGeometryExport: {scene.name}: {error}");
                }
            }
            Debug.Log($"StageGeometryExport: {Folder} に書き出した");
        }

        private static void Write(StringBuilder text, object value)
        {
            switch (value)
            {
                case null:
                    text.Append("null");
                    return;
                case bool flag:
                    text.Append(flag ? "true" : "false");
                    return;
                case string s:
                    text.Append('"').Append(s.Replace("\\", "\\\\").Replace("\"", "\\\"")).Append('"');
                    return;
                case float f:
                    text.Append(float.IsNaN(f) || float.IsInfinity(f) ? "0" : f.ToString("R", CultureInfo.InvariantCulture));
                    return;
                case Enum e:
                    text.Append(Convert.ToInt64(e, CultureInfo.InvariantCulture));
                    return;
                case IDictionary map:
                    text.Append('{');
                    foreach (DictionaryEntry entry in map)
                    {
                        text.Append('"').Append(entry.Key).Append("\":");
                        Write(text, entry.Value);
                        text.Append(",\n");
                    }
                    Close(text, '}');
                    return;
                case IEnumerable list:
                    text.Append('[');
                    foreach (object item in list)
                    {
                        Write(text, item);
                        text.Append(",\n");
                    }
                    Close(text, ']');
                    return;
            }
            Type type = value.GetType();
            if (type.IsPrimitive)
            {
                text.Append(Convert.ToString(value, CultureInfo.InvariantCulture));
                return;
            }
            text.Append('{');
            for (Type t = type; t != null && t != typeof(object) && t != typeof(ValueType); t = t.BaseType)
            {
                foreach (FieldInfo field in t.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
                {
                    text.Append('"').Append(field.Name).Append("\":");
                    Write(text, field.GetValue(value));
                    text.Append(',');
                }
            }
            Close(text, '}');
        }

        private static void Close(StringBuilder text, char end)
        {
            while (text.Length > 0 && (text[text.Length - 1] == ',' || text[text.Length - 1] == '\n'))
            {
                text.Length--;
            }
            text.Append(end);
        }
    }
}
