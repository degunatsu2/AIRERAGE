using System;
using System.Collections.Generic;
using System.IO;
using Airerage.Runtime.Audio;
using UnityEditor;
using UnityEngine;

namespace Airerage.Editor
{
    /// <summary>
    /// 効果音の一覧（SoundBank）を、tools/audio/render_se.py --install が書いた se.json から作り直す（docs/18 4.22）。シーンは作り直さなくてよい。
    /// </summary>
    internal static class SoundBankBuilder
    {
        public const string TablePath = MusicAssets.SeFolder + "/se.json";
        public const string BankPath = "Assets/_Project/Resources/" + SoundBank.ResourcePath + ".asset";

        [Serializable]
        private sealed class Table
        {
            public Row[] sounds = new Row[0];
        }

        [Serializable]
        private sealed class Row
        {
            public string id = string.Empty;
            public string[] clips = new string[0];
            public bool tuned;
        }

        [MenuItem("Airerage/効果音の一覧を作り直す")]
        public static void Build()
        {
            var table = JsonUtility.FromJson<Table>(File.ReadAllText(TablePath));
            var entries = new List<SoundBank.Entry>();
            foreach (Row row in table.sounds)
            {
                if (!Enum.TryParse(row.id, out SoundId id))
                {
                    throw new InvalidDataException($"{TablePath}: SoundId にない名前 {row.id}");
                }
                entries.Add(new SoundBank.Entry
                {
                    Id = id,
                    Tuned = row.tuned,
                    Clips = Array.ConvertAll(row.clips, clip => MusicAssets.LoadSe($"{MusicAssets.SeFolder}/{clip}.wav")),
                });
            }
            var bank = AssetDatabase.LoadAssetAtPath<SoundBank>(BankPath);
            if (bank == null)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(BankPath));
                bank = ScriptableObject.CreateInstance<SoundBank>();
                AssetDatabase.CreateAsset(bank, BankPath);
            }
            bank.Configure(entries.ToArray());
            EditorUtility.SetDirty(bank);
            AssetDatabase.SaveAssets();
            Debug.Log($"効果音の一覧を作り直した: {entries.Count} 種類");
        }
    }
}
