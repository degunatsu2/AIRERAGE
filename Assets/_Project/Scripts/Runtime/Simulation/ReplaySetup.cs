using System;
using System.Collections.Generic;
using Airerage.Core.Common;
using Airerage.Core.Items;
using Airerage.Core.Match;
using Airerage.Core.Simulation;
using UnityEngine;
using NVector3 = System.Numerics.Vector3;

namespace Airerage.Runtime.Simulation
{
    /// <summary>
    /// 試合の始めの設定（docs/23_quality_up_plan.md T10-9）。試合の記録（Core の MatchRecording.Setup）に JSON で入れ、再生のときに
    /// 同じワールドを作り直す（MatchWorldFactory）。ステージの地形・ギミック・コインの地点は、同じ版のビルドなら同じシーンから同じに
    /// 作れるので入れない（シーンの名前だけ）。ワールドを作る値（ルール・キャラクターの調整値・出現位置・チーム・アイテム）はすべて入れる。
    /// 名前・キャラクターの番号・CPU かどうか・日時は表示用（ワールドには使わない）。
    /// ネットワーク対戦の開始のメッセージと同じく JsonUtility で書く（小数は同じ値に読み戻せる。PC の間で確かめ済み。docs/10 T2-9）。
    /// </summary>
    [Serializable]
    public sealed class ReplaySetup
    {
        /// <summary>モード（表示と並べ替えに使う。Modes の値）。</summary>
        public string Mode = Modes.Local;

        /// <summary>ステージのシーンの名前（StageDefinition.SceneName）。</summary>
        public string StageScene = string.Empty;

        /// <summary>ステージの番号（StageCatalog の番号。分からなければ -1）。</summary>
        public int Stage = -1;

        public MatchRules Match = new MatchRules();

        /// <summary>使うキャラクターの調整値（試合を始めたときの値。同じキャラクターは重ねない。ネットワーク対戦の開始のメッセージと同じ）。</summary>
        public CharacterConfig[] Characters = new CharacterConfig[0];

        /// <summary>プレイヤーごとの、Characters の番号。</summary>
        public int[] Picks = new int[0];

        /// <summary>プレイヤーごとのキャラクターの番号（CharacterRoster の番号。表示用）。</summary>
        public int[] CharacterIds = new int[0];

        /// <summary>プレイヤーごとのキャラクターのアセットの名前（表示用。番号が変わっても分かるように）。</summary>
        public string[] CharacterKeys = new string[0];

        /// <summary>プレイヤーごとのプレイヤーネーム（表示用）。</summary>
        public string[] Names = new string[0];

        /// <summary>プレイヤーごとの出現位置（x, y, z を並べる）。</summary>
        public float[] Spawns = new float[0];

        /// <summary>プレイヤーごとの出現したときの向き（1 か -1）。</summary>
        public int[] Facings = new int[0];

        /// <summary>プレイヤーごとのチームの番号（0 は個人戦）。</summary>
        public int[] Teams = new int[0];

        /// <summary>プレイヤーごとの、プリアイテムで持って始めるアイテム（人ごとに ItemCatalog.BagSlots 個。なしは 0）。</summary>
        public int[] Items = new int[0];

        /// <summary>プレイヤーごとの、CPU の強さ（人は -1。表示用）。</summary>
        public int[] CpuLevels = new int[0];

        /// <summary>拠点を置かない試合か（タイムアタック）。</summary>
        public bool NoBank;

        /// <summary>記録した人のプレイヤーの番号（観戦は -1。再生の初めの視点）。</summary>
        public int Viewer;

        /// <summary>記録を始めた日時（UTC、ISO 8601）。</summary>
        public string Date = string.Empty;

        public int PlayerCount => Picks?.Length ?? 0;

        /// <summary>モードの名前。</summary>
        public static class Modes
        {
            public const string Local = "local";
            public const string Single = "single";
            public const string TimeAttack = "timeattack";
            public const string Online = "online";
        }

        /// <summary>
        /// プレイヤー p を加える（ワールドに加える順と同じ順に呼ぶ）。調整値は写さずに持つ（ToJson で書くときの値になる。ワールドは
        /// MatchWorldFactory.FromStored で JSON から読み直した値で作るので、記録と試合が同じ値になる）。
        /// </summary>
        public void AddPlayer(CharacterConfig config, int characterId, string characterKey, string name, NVector3 spawn, int facing, int team,
            IReadOnlyList<ItemId> items, int cpuLevel)
        {
            if (config == null)
            {
                throw new ArgumentNullException(nameof(config));
            }
            int p = PlayerCount;
            int pick = Characters == null ? -1 : Array.IndexOf(Characters, config);
            if (pick < 0)
            {
                Characters = Append(Characters, config);
                pick = Characters.Length - 1;
            }
            Picks = Append(Picks, pick);
            CharacterIds = Append(CharacterIds, characterId);
            CharacterKeys = Append(CharacterKeys, characterKey ?? string.Empty);
            Names = Append(Names, name ?? string.Empty);
            Spawns = Append(Append(Append(Spawns, spawn.X), spawn.Y), spawn.Z);
            Facings = Append(Facings, facing >= 0 ? 1 : -1);
            Teams = Append(Teams, team);
            int slots = ItemCatalog.BagSlots;
            var row = new int[slots];
            for (int i = 0; items != null && i < items.Count && i < slots; i++)
            {
                row[i] = (int)items[i];
            }
            int[] all = Items ?? new int[0];
            Array.Resize(ref all, (p + 1) * slots);
            Array.Copy(row, 0, all, p * slots, slots);
            Items = all;
            CpuLevels = Append(CpuLevels, cpuLevel);
        }

        /// <summary>プレイヤー p のキャラクターの調整値。</summary>
        public CharacterConfig ConfigOf(int p)
        {
            return Characters[Picks[p]];
        }

        public NVector3 SpawnOf(int p)
        {
            return new NVector3(Spawns[p * 3], Spawns[p * 3 + 1], Spawns[p * 3 + 2]);
        }

        public ItemId[] ItemsOf(int p)
        {
            var items = new List<ItemId>();
            int slots = ItemCatalog.BagSlots;
            for (int i = 0; Items != null && i < slots && p * slots + i < Items.Length; i++)
            {
                if (Items[p * slots + i] != 0)
                {
                    items.Add((ItemId)Items[p * slots + i]);
                }
            }
            return items.ToArray();
        }

        public string NameOf(int p)
        {
            return Names != null && p < Names.Length ? Names[p] : string.Empty;
        }

        public bool IsCpu(int p)
        {
            return CpuLevels != null && p < CpuLevels.Length && CpuLevels[p] >= 0;
        }

        public string ToJson()
        {
            return JsonUtility.ToJson(this);
        }

        /// <summary>
        /// JSON を読み、ワールドを作れる形か確かめる（人数がそろっていない・値が範囲の外なら FormatException。共有されたファイルを読むとき）。
        /// </summary>
        public static ReplaySetup FromJson(string json)
        {
            if (string.IsNullOrWhiteSpace(json))
            {
                throw new FormatException("試合の始めの設定が空です");
            }
            ReplaySetup setup;
            try
            {
                setup = JsonUtility.FromJson<ReplaySetup>(json);
            }
            catch (ArgumentException e)
            {
                throw new FormatException($"試合の始めの設定を読めません: {e.Message}", e);
            }
            if (setup == null)
            {
                throw new FormatException("試合の始めの設定を読めません");
            }
            setup.Validate();
            return setup;
        }

        /// <summary>ワールドを作れる形か確かめる（だめなら FormatException）。</summary>
        public void Validate()
        {
            int count = PlayerCount;
            if (count < 1 || count > Airerage.Core.Replay.MatchRecording.MaxPlayers)
            {
                throw new FormatException($"試合の始めの設定の人数が正しくありません（{count}）");
            }
            if (Match == null)
            {
                throw new FormatException("試合の始めの設定にルールがありません");
            }
            if (Spawns == null || Spawns.Length != count * 3 || Facings == null || Facings.Length != count || Teams == null || Teams.Length != count)
            {
                throw new FormatException("試合の始めの設定の出現位置・向き・チームの数が人数と合いません");
            }
            if (Characters == null || Characters.Length < 1 || Characters.Length > count)
            {
                throw new FormatException($"試合の始めの設定のキャラクターの数が正しくありません（{Characters?.Length ?? 0}）");
            }
            for (int c = 0; c < Characters.Length; c++)
            {
                if (Characters[c] == null)
                {
                    throw new FormatException($"試合の始めの設定の {c + 1} 番目のキャラクターがありません");
                }
                try
                {
                    Characters[c].Validate();
                }
                catch (InvalidTuningException e)
                {
                    throw new FormatException($"試合の始めの設定の {c + 1} 番目のキャラクターの調整値が正しくありません: {e.Message}", e);
                }
            }
            for (int p = 0; p < count; p++)
            {
                if (Picks[p] < 0 || Picks[p] >= Characters.Length)
                {
                    throw new FormatException($"試合の始めの設定のプレイヤー {p + 1} のキャラクターが範囲の外です（{Picks[p]}）");
                }
                if (Teams[p] < 0 || Teams[p] > TeamRules.MaxTeams)
                {
                    throw new FormatException($"試合の始めの設定のプレイヤー {p + 1} のチームが正しくありません（{Teams[p]}）");
                }
                for (int i = 0; i < 3; i++)
                {
                    float v = Spawns[p * 3 + i];
                    if (float.IsNaN(v) || float.IsInfinity(v))
                    {
                        throw new FormatException($"試合の始めの設定のプレイヤー {p + 1} の出現位置が数ではありません");
                    }
                }
                foreach (ItemId item in ItemsOf(p))
                {
                    if (!ItemCatalog.IsValid(item) && item != ItemId.Random)
                    {
                        throw new FormatException($"試合の始めの設定のプレイヤー {p + 1} のアイテムが正しくありません（{(int)item}）");
                    }
                }
            }
            try
            {
                Match.Validate().ThrowIfInvalid();
            }
            catch (InvalidTuningException e)
            {
                throw new FormatException($"試合の始めの設定のルールが正しくありません: {e.Message}", e);
            }
        }

        private static T[] Append<T>(T[] array, T value)
        {
            T[] result = array ?? new T[0];
            Array.Resize(ref result, result.Length + 1);
            result[result.Length - 1] = value;
            return result;
        }
    }
}
