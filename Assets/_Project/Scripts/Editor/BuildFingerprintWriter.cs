using System.IO;
using Airerage.Runtime.Flow;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Airerage.Editor
{
    /// <summary>
    /// ビルドの前に、シミュレーションの版の指紋（BuildFingerprint）をソースから作って Resources に置き、ビルドの後に消す（docs/23 T10-1）。
    /// 置くファイル（Assets/_Project/Resources/Generated/）は Git に入れない（.gitignore）。
    /// </summary>
    public sealed class BuildFingerprintWriter : IPreprocessBuildWithReport, IPostprocessBuildWithReport
    {
        private const string Folder = "Assets/_Project/Resources/Generated";
        private const string FilePath = Folder + "/BuildFingerprint.txt";

        public int callbackOrder => 0;

        public void OnPreprocessBuild(BuildReport report)
        {
            Write();
        }

        public void OnPostprocessBuild(BuildReport report)
        {
            if (AssetDatabase.IsValidFolder(Folder))
            {
                AssetDatabase.DeleteAsset(Folder);
            }
        }

        /// <summary>指紋を作って Resources に置く（テストとメニューからも使う）。置いた指紋を返す。</summary>
        public static string Write()
        {
            string fingerprint = BuildFingerprint.Compute(Path.Combine(Application.dataPath, "_Project", "Scripts"));
            Directory.CreateDirectory(Folder);
            File.WriteAllText(FilePath, fingerprint + "\n");
            AssetDatabase.ImportAsset(FilePath, ImportAssetOptions.ForceSynchronousImport);
            Debug.Log($"BuildFingerprintWriter: ビルドの指紋 {fingerprint} を {FilePath} に置きました");
            return fingerprint;
        }
    }
}
