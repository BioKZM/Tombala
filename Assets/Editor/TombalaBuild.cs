using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Tombala.EditorTools
{
    /// <summary>Üst menü: Tombala > Build Al. Arkadaşlara gidecek Windows sürümünü Builds/Tombala klasörüne çıkarır.</summary>
    public static class TombalaBuild
    {
        const string OutputPath = "Builds/Tombala/Tombala.exe";

        [MenuItem("Tombala/Build Al")]
        public static void Build()
        {
            BuildReport report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { "Assets/Scenes/Tombala.unity" },
                locationPathName = OutputPath,
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.None
            });
            if (report.summary.result == BuildResult.Succeeded) Debug.Log("[Tombala] Build hazır: " + Path.GetFullPath(OutputPath));
            else Debug.LogError("[Tombala] Build alınamadı: " + report.summary.result + ", hata sayısı " + report.summary.totalErrors);
        }

        [MenuItem("Tombala/Sahneyi Aç")]
        public static void OpenScene() => UnityEditor.SceneManagement.EditorSceneManager.OpenScene("Assets/Scenes/Tombala.unity");
    }
}
