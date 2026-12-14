using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using UnityEngine;

namespace Airerage.Runtime.Flow
{
    /// <summary>
    /// ビルドの「シミュレーションの版」の指紋（docs/23 T10-1）。ネットワーク対戦は全員が同じシミュレーションを動かすので、違う版のビルドどうしが
    /// つながると試合の途中でずれる。接続の最初にホストとクライアントが指紋を照らし合わせ、違えば断る。
    /// - 指紋は、試合の結果に関わるコード（SourceFolders のフォルダの .cs）の中身から作る SHA-256 の先頭 16 文字。改行は LF にそろえ、
    ///   UTF-8 の BOM は除く（Windows の checkout の改行で変わらないように）。並びはパスの順（大文字小文字を区別する）。
    /// - エディタでは、その場でソースから作る（Multiplayer Play Mode の仮想のプレイヤーも同じ値）。ビルドでは、ビルドの前にエディタが
    ///   作って Resources に置いた値（BuildFingerprintWriter）を読む。どちらも同じソースなら同じ値になる。
    /// </summary>
    public static class BuildFingerprint
    {
        /// <summary>ビルドに入れる指紋のテキストの Resources の名前。</summary>
        public const string ResourceName = "Generated/BuildFingerprint";

        /// <summary>指紋に入れるフォルダ（Assets/_Project/Scripts から）。テストのフォルダは入れない。</summary>
        public static readonly string[] SourceFolders =
        {
            "Core", "Net", "Runtime/Simulation", "Runtime/Input", "Runtime/Data", "Runtime/Flow", "Editor/Stages",
        };

        /// <summary>指紋の文字数。</summary>
        public const int Length = 16;

        private static string _value;

        /// <summary>このビルドの指紋（エディタではソースから、ビルドでは Resources から。最初に読んだ値を使い続ける）。</summary>
        public static string Value
        {
            get
            {
                if (_value == null)
                {
                    _value = Load();
                }
                return _value;
            }
        }

        /// <summary>画面に出す短い形（先頭 8 文字）。</summary>
        public static string Short(string fingerprint)
        {
            if (string.IsNullOrEmpty(fingerprint))
            {
                return "?";
            }
            return fingerprint.Length > 8 ? fingerprint.Substring(0, 8) : fingerprint;
        }

        private static string Load()
        {
#if UNITY_EDITOR
            return Compute(Path.Combine(Application.dataPath, "_Project", "Scripts"));
#else
            TextAsset asset = Resources.Load<TextAsset>(ResourceName);
            if (asset == null || string.IsNullOrWhiteSpace(asset.text))
            {
                // エディタの BuildFingerprintWriter を通らずに作ったビルド。どの版とも一致しないようにする（黙って同じとみなさない）。
                Debug.LogError($"BuildFingerprint: ビルドに指紋（Resources/{ResourceName}）がありません。ネットワーク対戦は同じ指紋のない相手とはつながりません");
                return "missing-" + Application.version;
            }
            return asset.text.Trim();
#endif
        }

        /// <summary>
        /// scriptsRoot（Assets/_Project/Scripts）の SourceFolders の .cs から指紋を作る。フォルダがなければ、その分は入れない
        /// （どのフォルダもなければ ArgumentException）。
        /// </summary>
        public static string Compute(string scriptsRoot)
        {
            var files = new List<string>();
            foreach (string folder in SourceFolders)
            {
                string path = Path.Combine(scriptsRoot, folder.Replace('/', Path.DirectorySeparatorChar));
                if (Directory.Exists(path))
                {
                    files.AddRange(Directory.GetFiles(path, "*.cs", SearchOption.AllDirectories));
                }
            }
            if (files.Count == 0)
            {
                throw new ArgumentException($"指紋を作るソースがありません: {scriptsRoot}", nameof(scriptsRoot));
            }
            var entries = new List<KeyValuePair<string, string>>(files.Count);
            string root = Path.GetFullPath(scriptsRoot);
            foreach (string file in files)
            {
                string relative = Path.GetFullPath(file).Substring(root.Length).TrimStart('/', '\\').Replace('\\', '/');
                entries.Add(new KeyValuePair<string, string>(relative, file));
            }
            entries.Sort((a, b) => string.CompareOrdinal(a.Key, b.Key));
            using (SHA256 sha = SHA256.Create())
            {
                foreach (KeyValuePair<string, string> entry in entries)
                {
                    byte[] name = Encoding.UTF8.GetBytes(entry.Key + "\n");
                    sha.TransformBlock(name, 0, name.Length, null, 0);
                    byte[] body = Encoding.UTF8.GetBytes(Normalize(File.ReadAllText(entry.Value, Encoding.UTF8)) + "\n");
                    sha.TransformBlock(body, 0, body.Length, null, 0);
                }
                sha.TransformFinalBlock(Array.Empty<byte>(), 0, 0);
                var hex = new StringBuilder(Length);
                for (int i = 0; i < Length / 2; i++)
                {
                    hex.Append(sha.Hash[i].ToString("x2"));
                }
                return hex.ToString();
            }
        }

        // 改行を LF に、先頭の BOM を除く（File.ReadAllText は BOM を読み飛ばすが、念のため）。
        private static string Normalize(string text)
        {
            if (text.Length > 0 && text[0] == '﻿')
            {
                text = text.Substring(1);
            }
            return text.Replace("\r\n", "\n").Replace('\r', '\n');
        }
    }
}
